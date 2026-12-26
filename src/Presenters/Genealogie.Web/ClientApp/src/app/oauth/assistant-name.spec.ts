import { assistantName } from './assistant-name';

describe('assistantName', () => {
  it('names the assistants Arboria sends authorizations back to', () => {
    expect(assistantName('claude.ai')).toBe('Claude');
    expect(assistantName('chatgpt.com')).toBe('ChatGPT');
  });

  it('names any other client plainly', () => {
    expect(assistantName('localhost')).toBe('Une application');
  });
});
