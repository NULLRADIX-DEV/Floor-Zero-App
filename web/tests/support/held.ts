// an answer that comes when the test says so
export function held<T>() {
  let give!: (value: T) => void;
  let fail!: (problem: unknown) => void;
  const promise = new Promise<T>((resolve, reject) => {
    give = resolve;
    fail = reject;
  });
  return { promise, give, fail };
}
