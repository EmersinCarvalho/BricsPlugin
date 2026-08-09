# Prompt para criar a API de upload de demos

Copie o conteúdo da seção **Prompt** e entregue ao agente responsável pelo
site que receberá as demos do plugin Brics.

## Prompt

Analise o projeto existente do site e implemente, usando a arquitetura,
framework, ORM, autenticação, banco e sistema de armazenamento que ele já
utiliza, uma API de recebimento e consulta de demos de partidas CS2.

Não crie um projeto separado se o site já possuir backend. Antes de alterar
arquivos, identifique as convenções existentes para rotas, controllers,
services, migrations, variáveis de ambiente, validação, testes e storage.

### Objetivo

O endpoint receberá o arquivo `.dem` real gravado pelo SourceTV, acompanhado
dos metadados da partida. O envio é feito por um plugin CounterStrikeSharp
chamado Brics.

### Endpoint obrigatório

```http
POST /api/demos
Authorization: Bearer <TOKEN>
Content-Type: multipart/form-data; boundary=...
```

O token deve ser configurado por variável de ambiente no site, por exemplo:

```env
BRICS_DEMO_API_TOKEN=troque-por-um-token-forte
```

Nunca inclua o token diretamente no código, banco, respostas ou logs. Faça
comparação segura do token e retorne HTTP `401` quando ele estiver ausente ou
incorreto. Se o framework aplicar CSRF a rotas web, registre este endpoint no
grupo de API apropriado; não desative a proteção globalmente.

### Multipart enviado pelo plugin

| Campo | Tipo | Obrigatório | Exemplo |
| --- | --- | --- | --- |
| `demo` | arquivo binário | sim | `Id-121-de_mirage-Time AvsTime B.dem` |
| `demo_name` | texto | sim | `Id-121-de_mirage-Time AvsTime B.dem` |
| `match_id` | texto/integer serializado | sim | `121` |
| `map` | texto | sim | `de_mirage` |
| `team1` | texto Unicode | não | `TIME-☛Lapiz da Silva☚` |
| `team2` | texto Unicode | não | `TIME-BLACK SPERM` |
| `status` | texto | sim | `disponivel` |

O arquivo usa `Content-Type: application/octet-stream`. Não dependa somente
desse MIME para validá-lo.

Exemplo conceitual com cURL:

```bash
curl -X POST "https://site.exemplo/api/demos" \
  -H "Authorization: Bearer TOKEN" \
  -F "demo=@Id-121-de_mirage-TimeAvsTimeB.dem;type=application/octet-stream" \
  -F "demo_name=Id-121-de_mirage-TimeAvsTimeB.dem" \
  -F "match_id=121" \
  -F "map=de_mirage" \
  -F "team1=TIME-☛Lapiz da Silva☚" \
  -F "team2=TIME-BLACK SPERM" \
  -F "status=disponivel"
```

### Validação obrigatória

- Exigir `demo`, `demo_name`, `match_id`, `map` e `status`.
- Aceitar inicialmente apenas `status=disponivel`.
- Exigir `match_id` inteiro positivo.
- Exigir mapa em formato seguro, preferencialmente começando com `de_`.
- Exigir nome terminado em `.dem`, sem caminhos absolutos, `/`, `\\`, `..`,
  caracteres de controle ou tentativa de path traversal.
- Confirmar que o arquivo não está vazio.
- Aplicar limite de tamanho configurável. Use como padrão `2 GB`, ajustando
  também proxy reverso, servidor web e framework para uploads desse tamanho.
- Preservar corretamente nomes Unicode de times e arquivos.
- Não confiar no caminho nem no nome enviado para decidir o destino físico.

Para arquivos grandes, faça streaming para arquivo temporário ou object
storage. Não carregue toda a demo em memória.

### Armazenamento

Use o storage já adotado pelo site. Se não existir uma solução definida,
implemente uma abstração compatível com disco local e preparada para S3 ou
outro object storage.

- Grave primeiro em destino temporário.
- Calcule tamanho e SHA-256 durante ou após o streaming.
- Só marque a demo como disponível depois que o arquivo estiver persistido.
- Gere a chave física no servidor, por exemplo
  `demos/{match_id}/{uuid}.dem`; mantenha `demo_name` apenas como nome de
  exibição/download.
- Remova arquivos temporários quando validação ou persistência falhar.
- Nunca exponha um caminho absoluto do servidor em respostas públicas.

### Banco de dados

Crie uma migration e um model equivalentes a:

| Coluna | Tipo/observação |
| --- | --- |
| `id` | chave primária |
| `match_id` | inteiro, indexado |
| `map` | string, indexada |
| `team1` | string Unicode, nullable |
| `team2` | string Unicode, nullable |
| `demo_name` | string Unicode |
| `storage_key` | string única, não pública |
| `size_bytes` | inteiro de 64 bits |
| `sha256` | string de 64 caracteres |
| `status` | enum/string controlada |
| `uploaded_at` | data UTC |
| `created_at` / `updated_at` | timestamps do projeto |

Crie uma restrição única apropriada para tornar o recebimento idempotente,
por exemplo `(match_id, map, demo_name)`.

O plugin tenta enviar até três vezes. Se a mesma requisição chegar novamente:

- se chave lógica e SHA-256 forem iguais, não duplique arquivo nem registro;
  retorne HTTP `200` informando que a demo já existia;
- se a chave for igual mas o conteúdo for diferente, preserve o arquivo já
  válido e retorne HTTP `409`, ou versione a substituição de maneira explícita
  conforme as regras já usadas pelo site.

Evite estados em que o banco confirme a demo mas o arquivo não exista. Use
transação e compensação/limpeza quando necessário.

### Respostas da API

Criação bem-sucedida — HTTP `201`:

```json
{
  "success": true,
  "message": "Demo uploaded",
  "data": {
    "id": 456,
    "match_id": 121,
    "map": "de_mirage",
    "demo_name": "Id-121-de_mirage-TIME-☛Lapiz da Silva☚vsTIME-BLACK SPERM.dem",
    "size_bytes": 123456789,
    "sha256": "HASH_SHA256",
    "status": "disponivel"
  }
}
```

Reenvio idempotente — HTTP `200`:

```json
{
  "success": true,
  "message": "Demo already uploaded",
  "data": {
    "id": 456
  }
}
```

Erros devem seguir o padrão já usado pelo site e retornar, conforme o caso:

- `400` para multipart ou campos ausentes;
- `401` para token inválido;
- `409` para conflito de conteúdo;
- `413` para arquivo maior que o limite;
- `422` para dados ou extensão inválidos;
- `500` apenas para falhas internas inesperadas, sem expor stack trace.

### Consulta e download

Implemente também, seguindo as regras de acesso existentes no site:

```http
GET /api/demos?match_id=121
GET /api/demos/{id}
GET /api/demos/{id}/download
```

- A listagem deve aceitar paginação e filtro por `match_id`, `map` e `status`.
- O download deve usar streaming e `Content-Disposition` com nome seguro.
- Não permita construir caminhos a partir de parâmetros do usuário.
- Decida se consulta/download são públicos, autenticados ou restritos a
  administradores conforme o sistema de permissões existente; documente a
  decisão.

### Observabilidade e segurança

- Registre ID da demo, `match_id`, tamanho, hash, duração e resultado do
  upload, sem registrar token ou conteúdo binário.
- Aplique rate limit específico para o IP/servidor autorizado sem impedir os
  três retries legítimos do plugin.
- Se o site possui auditoria, registre criação, conflito e download.
- Use nomes e mensagens consistentes com o idioma e padrão do projeto.

### Testes obrigatórios

Crie testes automatizados para:

1. upload válido com arquivo e metadados;
2. nomes Unicode de arquivo e times;
3. ausência e erro do Bearer Token;
4. campo obrigatório ausente;
5. arquivo vazio, extensão inválida e path traversal;
6. arquivo acima do limite;
7. persistência do arquivo e do registro com tamanho e SHA-256 corretos;
8. retry idempotente sem duplicação;
9. conflito com mesmo nome e conteúdo diferente;
10. limpeza do temporário quando ocorrer falha;
11. listagem, filtros e download por streaming;
12. arquivo inexistente no storage retornando erro controlado.

### Entrega esperada

Ao terminar:

- execute migrations, lint, testes e build aplicáveis ao projeto;
- apresente os arquivos alterados;
- informe as variáveis de ambiente necessárias;
- informe qualquer configuração necessária no Nginx, Apache, IIS, CDN ou
  proxy para aceitar uploads grandes;
- mostre um exemplo real de teste com cURL;
- documente o endpoint final que deverá ser colocado em `DemoApiUrl` no
  plugin Brics;
- não declare a tarefa concluída se o arquivo for apenas registrado no banco:
  confirme que o binário `.dem` é efetivamente recebido e persistido.
