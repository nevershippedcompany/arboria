/** A text on a few lines of some width, the last one shortened if needed. */
export function wrap(text: string, width: number, maximum = 2): string[] {
  const lines: string[] = [];
  let current = '';
  for (const word of text.trim().split(/\s+/)) {
    if (!current) current = word;
    else if ((current + ' ' + word).length <= width) current += ' ' + word;
    else {
      lines.push(current);
      current = word;
    }
  }
  if (current) lines.push(current);
  const shown = lines.slice(0, maximum).map((line) => (line.length > width ? line.slice(0, width - 1) + '…' : line));
  if (lines.length > maximum) shown[maximum - 1] = shown[maximum - 1].slice(0, width - 1).replace(/…?$/, '…');
  return shown;
}
