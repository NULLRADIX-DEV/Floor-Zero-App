namespace FloorZero.Core.Activity;

public enum ActivityKind { Writing, Searching, Running, Talking, Thinking, Planning, Reviewing, Waiting, Free }

public enum LogGroup { Messages, Work, Archive, Decisions, Trouble, Details }

public sealed record Activity(ActivityKind Kind, string Text);
