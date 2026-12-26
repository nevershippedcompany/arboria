import { prepareDocument } from './prepare-document';

// The simulated browser of the tests cannot read the bytes of a file by itself.
Blob.prototype.arrayBuffer ??= function (this: Blob) {
  return new Promise((resolve) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as ArrayBuffer);
    reader.readAsArrayBuffer(this);
  });
};

describe('prepareDocument', () => {
  const converted = new File(['x'], 'converted.jpg', { type: 'image/jpeg' });
  const prepare = (bytes: number[], type: string, maximum = 100) => {
    const file = new File([new Uint8Array(bytes)], 'fichier', { type });
    return prepareDocument(file, maximum, async () => converted).then((sent) => (sent === file ? 'untouched' : 'converted'));
  };

  it('sends a PDF and a plain picture untouched', async () => {
    expect(await prepare([1, 2, 3], 'application/pdf')).toBe('untouched');
    expect(await prepare([1, 0xff, 0xd9], 'image/jpeg')).toBe('untouched');
    expect(await prepare([1, 2, 3], 'image/png')).toBe('untouched');
  });

  it('converts a picture that is too large, of another format, or followed by other data', async () => {
    expect(await prepare([1, 0xff, 0xd9], 'image/jpeg', 2)).toBe('converted');
    expect(await prepare([1, 2, 3], 'image/heic')).toBe('converted');
    expect(await prepare([0xff, 0xd9, 7], 'image/jpeg')).toBe('converted');
  });
});
