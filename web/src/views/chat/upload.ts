import { CallProblem } from '../../api/call';
import { storedSecret } from '../../api/secret';
import type { AppError } from '../../api/types.gen';

export type Upload = (
  chat: string,
  file: File,
  progress: (part: number) => void,
  signal: AbortSignal,
) => Promise<string>;

export const tooLarge = 'Zu groß. Eine Datei darf höchstens 50 MB haben.';

function problemOf(request: XMLHttpRequest): CallProblem {
  if (request.status === 401) return new CallProblem('closed');
  if (request.status === 413) return new CallProblem('refused', tooLarge);
  if (request.status === 503) return new CallProblem('database');
  const error = request.response as AppError | null;
  return error?.code === 'refused'
    ? new CallProblem('refused', error.message)
    : new CallProblem('failed');
}

// fetch cannot tell how much has gone out
export const upload: Upload = (chat, file, progress, signal) =>
  new Promise((done, fail) => {
    const secret = storedSecret();
    if (secret === null) return fail(new CallProblem('closed'));
    const request = new XMLHttpRequest();
    request.open('PUT', `/files/${chat}`);
    request.setRequestHeader('Authorization', `Bearer ${secret}`);
    request.setRequestHeader('X-File-Name', encodeURIComponent(file.name));
    request.responseType = 'json';
    request.upload.onprogress = ({ loaded, total }) => progress(total ? loaded / total : 0);
    request.onload = () => {
      const id = (request.response as { id?: string } | null)?.id;
      if (request.status === 200 && id) done(id);
      else fail(problemOf(request));
    };
    request.onerror = () => fail(new CallProblem('offline'));
    request.onabort = () => fail(new CallProblem('failed'));
    signal.addEventListener('abort', () => request.abort());
    request.send(file);
  });
