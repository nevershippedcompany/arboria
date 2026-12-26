const assistantsByHost: Record<string, string> = {
  'claude.ai': 'Claude',
  'chatgpt.com': 'ChatGPT',
};

/** The name of the assistant an authorization is sent back to, as the holder knows it. */
export function assistantName(host: string): string {
  return assistantsByHost[host] ?? 'Une application';
}
