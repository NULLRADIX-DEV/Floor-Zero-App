export type Spot =
  'chat-line' | 'chat-nav' | 'todo-nav' | 'entry' | 'card' | 'todo' | 'helena' | 'person' | 'desk';

export interface Rule {
  from?: readonly Spot[]; // the first one that is seen wins
  to?: readonly Spot[];
  then?: readonly Spot[]; // dots that flow on from the goal
  look: 'bubble' | 'card' | 'tick' | 'row' | 'width' | 'slide';
}

// row, width and slide are done by the list, the sheet and the dock themselves
export const rules = {
  sent: {
    from: ['chat-line'],
    to: ['entry', 'chat-nav'],
    then: ['person', 'desk'],
    look: 'bubble',
  },
  ordered: { from: ['helena'], to: ['desk', 'person'], look: 'card' },
  asked: { from: ['person', 'desk'], to: ['card', 'chat-nav'], look: 'card' },
  done: { from: ['desk', 'person'], to: ['todo', 'todo-nav'], look: 'tick' },
  ticked: { look: 'row' },
  sheet: { look: 'width' },
  chat: { look: 'slide' },
} satisfies Record<string, Rule>;
