import MarkdownIt from 'markdown-it';
import type { PlanCommentView } from '../../api/types.gen';

export type BlockKind = 'heading' | 'paragraph' | 'list' | 'table' | 'code';

export interface Block {
  number: number;
  kind: BlockKind;
  source: string;
  quote: string;
}

const quoteLength = 200;

const kinds: Record<string, BlockKind> = {
  heading_open: 'heading',
  paragraph_open: 'paragraph',
  blockquote_open: 'paragraph',
  bullet_list_open: 'list',
  ordered_list_open: 'list',
  table_open: 'table',
  fence: 'code',
  code_block: 'code',
};

const parser = new MarkdownIt({ html: false });

export function blocksOf(markdown: string): Block[] {
  const lines = markdown.split(/\r?\n/);
  return parser
    .parse(markdown, {})
    .filter(({ level, map, type }) => level === 0 && map && type in kinds)
    .map(({ map, type }, index) => {
      const source = lines
        .slice(...map!)
        .join('\n')
        .trimEnd();
      return {
        number: index + 1,
        kind: kinds[type]!,
        source,
        quote: source.slice(0, quoteLength),
      };
    });
}

// The sheet already carries the title
export const repeats = ({ kind, number, source }: Block, title: string) =>
  kind === 'heading' && number === 1 && source.replace(/^#+\s*|[\s#=-]+$/g, '') === title;

export interface Placed {
  at: Map<number, PlanCommentView[]>;
  earlier: PlanCommentView[];
}

export function placeComments(
  blocks: readonly Block[],
  comments: readonly PlanCommentView[],
): Placed {
  const placed: Placed = { at: new Map(), earlier: [] };
  for (const comment of comments) {
    const distance = (block: Block) => Math.abs(block.number - comment.block);
    const [nearest] = blocks
      .filter((block) => block.quote === comment.quote)
      .sort((one, other) => distance(one) - distance(other));
    if (!nearest) placed.earlier.push(comment);
    else placed.at.set(nearest.number, [...(placed.at.get(nearest.number) ?? []), comment]);
  }
  return placed;
}
