import { spawn } from "node:child_process";

export interface CommandResult {
  exitCode: number;
  stdout: string;
  stderr: string;
}

export function runCommand(
  command: string,
  args: string[],
  onStdout?: (line: string) => void,
  onStderr?: (line: string) => void
): Promise<CommandResult> {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { windowsHide: true });
    const stdoutChunks: string[] = [];
    const stderrChunks: string[] = [];

    child.stdout.on("data", (chunk: Buffer) => {
      const text = chunk.toString();
      stdoutChunks.push(text);
      text.split(/\r?\n/).filter(Boolean).forEach((line) => onStdout?.(line));
    });

    child.stderr.on("data", (chunk: Buffer) => {
      const text = chunk.toString();
      stderrChunks.push(text);
      text.split(/\r?\n/).filter(Boolean).forEach((line) => onStderr?.(line));
    });

    child.on("error", reject);
    child.on("close", (exitCode) => {
      resolve({
        exitCode: exitCode ?? -1,
        stdout: stdoutChunks.join(""),
        stderr: stderrChunks.join("")
      });
    });
  });
}
