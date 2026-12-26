import { InjectionToken } from '@angular/core';

/** Browsers of phones refuse to draw larger pictures. */
const MAXIMUM_PIXELS = 16_000_000;

/** Turns a picture the server would refuse into a plain JPEG. Replaced in tests, which have no canvas. */
export const CONVERT_PICTURE = new InjectionToken<(file: File) => Promise<File>>('CONVERT_PICTURE', {
  providedIn: 'root',
  factory: () => toJpeg,
});

/**
 * The file to send: the one chosen, untouched, unless it is a picture the server would refuse because it is too
 * large, of another format, or followed by data some phones add.
 */
export async function prepareDocument(file: File, maximumBytes: number, convert: (file: File) => Promise<File>): Promise<File> {
  if (!file.type.startsWith('image/')) return file;
  const isPlain = file.type === 'image/png' || (file.type === 'image/jpeg' && (await endsAsJpeg(file)));
  return isPlain && file.size <= maximumBytes ? file : convert(file);
}

async function endsAsJpeg(file: File): Promise<boolean> {
  const [first, second] = new Uint8Array(await file.slice(-2).arrayBuffer());
  return first === 0xff && second === 0xd9;
}

async function toJpeg(file: File): Promise<File> {
  const picture = await createImageBitmap(file);
  const scale = Math.min(1, Math.sqrt(MAXIMUM_PIXELS / (picture.width * picture.height)));
  const canvas = document.createElement('canvas');
  canvas.width = Math.floor(picture.width * scale);
  canvas.height = Math.floor(picture.height * scale);
  const context = canvas.getContext('2d')!;
  // JPEG has no transparency: without this, transparent areas would turn black.
  context.fillStyle = 'white';
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.drawImage(picture, 0, 0, canvas.width, canvas.height);
  picture.close();
  const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.9));
  if (!blob) throw new Error('The picture could not be converted.');
  return new File([blob], file.name.replace(/\.[^.]*$/, '') + '.jpg', { type: 'image/jpeg' });
}
