import { pace } from '../../motion/pace';

// what somebody says, feels and whom they turn to, each for its own time
export class Moment<Person> {
  speech = '';
  partner: Person | null = null; // of a talk that goes on
  private speechLeft = 0;
  private feelingLeft = 0;
  private greeted: Person | null = null;
  private greetingLeft = 0;

  get feels(): boolean {
    return this.feelingLeft > 0;
  }

  get turnedTo(): Person | null {
    return this.greeted ?? this.partner;
  }

  say(text: string): void {
    this.speech = text;
    this.speechLeft = pace.speech;
  }

  feel(seconds: number): void {
    this.feelingLeft = seconds;
  }

  greet(other: Person): void {
    this.greeted = other;
    this.greetingLeft = pace.speech;
  }

  // true when a bubble has just gone
  pass(seconds: number): boolean {
    this.speechLeft -= seconds;
    this.feelingLeft -= seconds;
    this.greetingLeft -= seconds;
    if (this.greetingLeft <= 0) this.greeted = null;
    if (this.speechLeft > 0 || !this.speech) return false;
    this.speech = '';
    return true;
  }

  // nothing is left to play
  calm(): void {
    this.feelingLeft = 0;
    this.greeted = null;
  }

  hush(): void {
    this.speech = '';
  }
}
