import MarkdownIt, { type StateCore, type Token } from 'markdown-it';

const markdown = new MarkdownIt({ html: false, linkify: true });
const { rules, renderToken } = markdown.renderer;
const { escapeHtml } = markdown.utils;

markdown.linkify.set({ fuzzyLink: false });
markdown.validateLink = (address) => /^(?:https?:\/\/|mailto:)/i.test(address.trim());

function withoutPictures(tokens: Token[], { Token }: StateCore): Token[] {
  let isInsideLink = false;
  return tokens.flatMap((token) => {
    if (token.type === 'link_open') isInsideLink = true;
    if (token.type === 'link_close') isInsideLink = false;
    if (token.type !== 'image') return token;

    const name = new Token('text', '', 0);
    name.content = token.content || 'Bild';
    if (isInsideLink) return name;
    const start = new Token('link_open', 'a', 1);
    start.attrs = [['href', String(token.attrGet('src'))]];
    return [start, name, new Token('link_close', 'a', -1)];
  });
}

// Only umlauts, other escapes could disguise the address
const shownAddress = (address: string) =>
  address.replace(/^mailto:/i, '').replace(/%C3%(?:84|96|9C|9F|A4|B6|BC)/gi, decodeURIComponent);
const bareAddress = (text: string) => text.replace(/^(?:https?:\/\/|mailto:)|\/$/gi, '');
const looksLikeAddress = (text: string) =>
  /:\/\/|\blocalhost\b|[^\s.。][.。][^\s.。]/i.test(text.normalize('NFKC').replace(/\p{Cf}/gu, ''));

// What a link shows as an address is always the one it opens
function withHonestLinks(tokens: Token[], { Token }: StateCore): Token[] {
  const words = (content: string) => Object.assign(new Token('text', '', 0), { content });
  const told: Token[] = [];
  let start: Token | undefined;
  let name: Token[] = [];

  for (const token of tokens) {
    if (token.type === 'link_open') [start, name] = [token, []];
    else if (token.type !== 'link_close' || !start) (start ? name : told).push(token);
    else {
      const address = String(start.attrGet('href'));
      const shown = [start, words(shownAddress(address)), token];
      const text = name.map(({ content }) => content).join('');

      if (start.markup === 'linkify' || start.markup === 'autolink') told.push(...shown);
      else if (looksLikeAddress(text) && bareAddress(text) !== bareAddress(address))
        told.push(...name, words(' '), ...shown);
      else told.push(start, ...name, token);
      start = undefined;
    }
  }
  return told;
}

markdown.core.ruler.push('app', (state) => {
  const { tokens } = state;
  const headings = tokens.filter(({ type }) => type.startsWith('heading_'));
  const levels = [...new Set(headings.map(({ tag }) => tag))].sort();
  for (const heading of headings) heading.tag = `h${Math.min(6, 3 + levels.indexOf(heading.tag))}`;

  for (const token of tokens) {
    if (token.children)
      token.children = withHonestLinks(withoutPictures(token.children, state), state);

    // The page allows no inline styles
    const align = String(token.attrGet('style') ?? '').replace('text-align:', '');
    if (align) token.attrs = [['class', align]];
  }
});

rules.link_open = (tokens, index) => {
  const address = escapeHtml(String(tokens[index]!.attrGet('href')));
  return `<a href="${address}" title="${address}" target="_blank" rel="noopener noreferrer">`;
};

rules.table_open = (tokens, index, options) =>
  `<div class="wide">${renderToken.call(markdown.renderer, tokens, index, options)}`;
rules.table_close = () => '</table></div>\n';

export const toHtml = (text: string): string => markdown.render(text);
