import https from "node:https";
import http from "node:http";
import dgram from "node:dgram";
import type { ExternalConnectivity, FirewallPortRule, NetworkDiagnostic, ServerInstance } from "../../shared/ipc";

interface PublicIpCache {
  ip: string | null;
  checkedAt: number;
}

interface PortCacheEntry extends ExternalConnectivity {
  expiresAt: number;
}

const publicIpTtlMs = 5 * 60 * 1000;
const portCheckTtlMs = 60 * 1000;
const requestTimeoutMs = 3500;

export class PublicConnectionService {
  private publicIpCache: PublicIpCache | null = null;
  private wanIpCache: PublicIpCache | null = null;
  private readonly portCache = new Map<number, PortCacheEntry>();

  public async getPublicIp(): Promise<string | null> {
    const now = Date.now();
    if (this.publicIpCache && now - this.publicIpCache.checkedAt < publicIpTtlMs) {
      return this.publicIpCache.ip;
    }

    const ip = await this.fetchPublicIp();
    this.publicIpCache = { ip, checkedAt: now };
    return ip;
  }

  public async checkPorts(publicIp: string | null, ports: number[]): Promise<Map<number, ExternalConnectivity>> {
    const uniquePorts = [...new Set(ports)];
    const entries = await Promise.all(uniquePorts.map(async (port) => [port, await this.checkPort(publicIp, port)] as const));
    return new Map(entries);
  }

  public async getNetworkDiagnostic(
    localIp: string,
    publicIp: string | null,
    firewallPorts: FirewallPortRule[],
    instances: ServerInstance[]
  ): Promise<NetworkDiagnostic> {
    const wanIp = await this.getWanIp();
    const natStatus = this.getNatStatus(publicIp, wanIp);
    const anyOnline = instances.some((instance) => instance.status === "online" || instance.status === "starting");
    const firewallStatus = this.getFirewallStatus(firewallPorts, instances);

    return {
      publicIp,
      wanIp,
      localIp,
      natStatus,
      portForwardingStatus: natStatus === "direct" ? "available" : natStatus === "cgnat" ? "unlikely" : "unknown",
      firewallStatus,
      serverStatus: anyOnline ? "online" : "offline",
      checkedAt: new Date().toISOString(),
      message: this.getDiagnosticMessage(natStatus, anyOnline),
      recommendations: this.getRecommendations(natStatus)
    };
  }

  private async getWanIp(): Promise<string | null> {
    const now = Date.now();
    if (this.wanIpCache && now - this.wanIpCache.checkedAt < publicIpTtlMs) {
      return this.wanIpCache.ip;
    }

    const ip = await this.fetchWanIpViaUpnp();
    this.wanIpCache = { ip, checkedAt: now };
    return ip;
  }

  private async checkPort(publicIp: string | null, port: number): Promise<ExternalConnectivity> {
    if (!publicIp) {
      return {
        status: "unavailable",
        checkedAt: null,
        message: "IP publico indisponivel. Verifique a conexao com a internet.",
        serverListening: false,
        externalValidated: false,
        routerForwarding: "unknown"
      };
    }

    const cached = this.portCache.get(port);
    if (cached && cached.expiresAt > Date.now()) {
      return cached;
    }

    const checkedAt = new Date().toISOString();
    const result: PortCacheEntry = {
      status: "unknown",
      checkedAt,
      message: "Nao foi possivel validar a acessibilidade externa por um teste externo.",
      serverListening: false,
      externalValidated: false,
      routerForwarding: "unknown",
      expiresAt: Date.now() + portCheckTtlMs
    };

    this.portCache.set(port, result);
    return result;
  }

  private async fetchPublicIp(): Promise<string | null> {
    const providers = ["https://api.ipify.org?format=json", "https://ifconfig.me/ip", "https://ipinfo.io/ip"];
    for (const provider of providers) {
      const ip = await this.requestIp(provider).catch(() => null);
      if (ip) {
        return ip;
      }
    }

    return null;
  }

  private async fetchWanIpViaUpnp(): Promise<string | null> {
    const location = await this.discoverUpnpLocation();
    if (!location) {
      return null;
    }

    const description = await this.requestText(location).catch(() => null);
    if (!description) {
      return null;
    }

    const controlUrl = this.extractControlUrl(description, location);
    const serviceType = this.extractServiceType(description);
    if (!controlUrl || !serviceType) {
      return null;
    }

    const soapBody = `<?xml version="1.0"?>
<s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" s:encodingStyle="http://schemas.xmlsoap.org/soap/encoding/">
  <s:Body>
    <u:GetExternalIPAddress xmlns:u="${serviceType}"></u:GetExternalIPAddress>
  </s:Body>
</s:Envelope>`;

    const response = await this.postSoap(controlUrl, serviceType, soapBody).catch(() => null);
    const match = response?.match(/<NewExternalIPAddress>([^<]+)<\/NewExternalIPAddress>/i);
    const ip = match?.[1]?.trim() ?? null;
    return ip && this.isIPv4(ip) ? ip : null;
  }

  private discoverUpnpLocation(): Promise<string | null> {
    return new Promise((resolve) => {
      const socket = dgram.createSocket("udp4");
      const message = [
        "M-SEARCH * HTTP/1.1",
        "HOST: 239.255.255.250:1900",
        'MAN: "ssdp:discover"',
        "MX: 2",
        "ST: urn:schemas-upnp-org:device:InternetGatewayDevice:1",
        "",
        ""
      ].join("\r\n");

      const timer = setTimeout(() => {
        socket.close();
        resolve(null);
      }, 2500);

      socket.on("message", (buffer) => {
        const response = buffer.toString();
        const location = response.match(/^location:\s*(.+)$/im)?.[1]?.trim();
        if (location) {
          clearTimeout(timer);
          socket.close();
          resolve(location);
        }
      });

      socket.on("error", () => {
        clearTimeout(timer);
        socket.close();
        resolve(null);
      });

      socket.send(Buffer.from(message), 1900, "239.255.255.250");
    });
  }

  private requestIp(url: string): Promise<string | null> {
    return new Promise((resolve) => {
      const request = https.get(url, { timeout: requestTimeoutMs }, (response) => {
        let body = "";
        response.setEncoding("utf8");
        response.on("data", (chunk) => {
          body += chunk;
        });
        response.on("end", () => {
          const trimmed = body.trim();
          const parsed = this.parseIpResponse(trimmed);
          resolve(parsed);
        });
      });

      request.on("timeout", () => {
        request.destroy();
        resolve(null);
      });
      request.on("error", () => resolve(null));
    });
  }

  private requestText(url: string): Promise<string> {
    const client = url.startsWith("https:") ? https : http;
    return new Promise((resolve, reject) => {
      const request = client.get(url, { timeout: requestTimeoutMs }, (response) => {
        let body = "";
        response.setEncoding("utf8");
        response.on("data", (chunk) => {
          body += chunk;
        });
        response.on("end", () => resolve(body));
      });

      request.on("timeout", () => {
        request.destroy();
        reject(new Error("Timeout ao consultar UPnP."));
      });
      request.on("error", reject);
    });
  }

  private postSoap(url: string, serviceType: string, body: string): Promise<string> {
    const target = new URL(url);
    const client = target.protocol === "https:" ? https : http;
    return new Promise((resolve, reject) => {
      const request = client.request(
        {
          method: "POST",
          hostname: target.hostname,
          port: target.port,
          path: `${target.pathname}${target.search}`,
          timeout: requestTimeoutMs,
          headers: {
            "Content-Type": 'text/xml; charset="utf-8"',
            SOAPAction: `"${serviceType}#GetExternalIPAddress"`,
            "Content-Length": Buffer.byteLength(body)
          }
        },
        (response) => {
          let responseBody = "";
          response.setEncoding("utf8");
          response.on("data", (chunk) => {
            responseBody += chunk;
          });
          response.on("end", () => resolve(responseBody));
        }
      );

      request.on("timeout", () => {
        request.destroy();
        reject(new Error("Timeout ao consultar IP WAN via UPnP."));
      });
      request.on("error", reject);
      request.end(body);
    });
  }

  private parseIpResponse(body: string): string | null {
    try {
      const parsed = JSON.parse(body) as { ip?: unknown };
      if (typeof parsed.ip === "string" && this.isIPv4(parsed.ip)) {
        return parsed.ip;
      }
    } catch {
      if (this.isIPv4(body)) {
        return body;
      }
    }

    return null;
  }

  private extractControlUrl(description: string, location: string): string | null {
    const serviceBlock = this.extractWanServiceBlock(description);
    const controlUrl = serviceBlock?.match(/<controlURL>([^<]+)<\/controlURL>/i)?.[1]?.trim();
    if (!controlUrl) {
      return null;
    }

    return new URL(controlUrl, location).toString();
  }

  private extractServiceType(description: string): string | null {
    const serviceBlock = this.extractWanServiceBlock(description);
    return serviceBlock?.match(/<serviceType>([^<]+)<\/serviceType>/i)?.[1]?.trim() ?? null;
  }

  private extractWanServiceBlock(description: string): string | null {
    const services = description.match(/<service>[\s\S]*?<\/service>/gi) ?? [];
    return (
      services.find((service) => /WANIPConnection|WANPPPConnection/i.test(service)) ??
      null
    );
  }

  private getNatStatus(publicIp: string | null, wanIp: string | null): NetworkDiagnostic["natStatus"] {
    if (!publicIp || !wanIp) {
      return "incomplete";
    }

    if (this.isPrivateOrReservedIPv4(wanIp) || publicIp !== wanIp) {
      return "cgnat";
    }

    return "direct";
  }

  private getFirewallStatus(firewallPorts: FirewallPortRule[], instances: ServerInstance[]): NetworkDiagnostic["firewallStatus"] {
    if (instances.length === 0) {
      return "closed";
    }

    const instancePorts = new Set(instances.map((instance) => instance.config.port));
    const matchingRules = firewallPorts.filter((rule) => instancePorts.has(rule.port));
    if (matchingRules.length === 0) {
      return "closed";
    }

    return matchingRules.some((rule) => rule.udp && rule.tcp) ? "open" : "partial";
  }

  private getDiagnosticMessage(status: NetworkDiagnostic["natStatus"], anyOnline: boolean): string {
    if (status === "direct") {
      return "Conexao direta detectada. Port Forwarding esta disponivel nesta rede.";
    }

    if (status === "cgnat") {
      return anyOnline
        ? "Servidor ativo. CGNAT detectado. Esta conexao nao permite Port Forwarding direto. Para hospedar um servidor CS2 com baixa latencia, solicite um IPv4 publico a sua operadora."
        : "CGNAT detectado. Esta conexao nao permite Port Forwarding direto. Para hospedar um servidor CS2 com baixa latencia, solicite um IPv4 publico a sua operadora.";
    }

    return "Diagnostico incompleto. Nao foi possivel confirmar o IP WAN do roteador.";
  }

  private getRecommendations(status: NetworkDiagnostic["natStatus"]): string[] {
    if (status !== "cgnat") {
      return [];
    }

    return [
      "Solicitar IPv4 publico a operadora.",
      "Usar Port Forwarding apenas com IPv4 publico.",
      "Considerar VPS ou servidor dedicado como alternativa profissional."
    ];
  }

  private isPrivateOrReservedIPv4(ip: string): boolean {
    const value = this.ipv4ToNumber(ip);
    return (
      this.isInRange(value, "10.0.0.0", 8) ||
      this.isInRange(value, "100.64.0.0", 10) ||
      this.isInRange(value, "172.16.0.0", 12) ||
      this.isInRange(value, "192.168.0.0", 16)
    );
  }

  private isInRange(value: number, base: string, cidr: number): boolean {
    const mask = 0xffffffff << (32 - cidr);
    return (value & mask) === (this.ipv4ToNumber(base) & mask);
  }

  private ipv4ToNumber(ip: string): number {
    return ip.split(".").reduce((value, part) => (value << 8) + Number(part), 0) >>> 0;
  }

  private isIPv4(value: string): boolean {
    const parts = value.split(".");
    return parts.length === 4 && parts.every((part) => {
      const numeric = Number(part);
      return Number.isInteger(numeric) && numeric >= 0 && numeric <= 255 && String(numeric) === part;
    });
  }
}
