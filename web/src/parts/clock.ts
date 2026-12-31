import { createSubscriber } from 'svelte/reactivity';

const minute = () => Math.floor(Date.now() / 60_000);

const subscribe = createSubscriber((update) => {
  let last = minute();
  const timer = setInterval(() => {
    if (minute() === last) return;
    last = minute();
    update();
  }, 1000);
  return () => clearInterval(timer);
});

export const clock = {
  get now(): Date {
    subscribe();
    return new Date();
  },
};
