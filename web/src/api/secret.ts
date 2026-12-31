const key = 'floorzero.secret';
const ticketKey = 'floorzero.ticket';

export const storedSecret = () => sessionStorage.getItem(key);
export const keepSecret = (secret: string) => sessionStorage.setItem(key, secret);

export const storedTicket = () => sessionStorage.getItem(ticketKey);
export const keepTicket = (ticket: string) => sessionStorage.setItem(ticketKey, ticket);
export const forgetTicket = () => sessionStorage.removeItem(ticketKey);
