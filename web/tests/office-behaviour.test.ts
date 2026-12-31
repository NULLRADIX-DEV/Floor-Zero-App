import { describe, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { standardLook } from '../src/office/figure/look';
import { Joint } from '../src/office/figure/pose';
import { local } from '../src/office/floor/local';
import { seats } from '../src/office/floor/seats';
import type { Spot } from '../src/office/floor/shapes';
import { pauseSpots } from '../src/office/floor/spots';
import { Body } from '../src/office/sim/body';
import type { OfficePerson } from '../src/office/state';
import { person as base } from './support/officePeople';
import { frame, office, start } from './support/officeRun';
import { seatNamed, seatSpot } from './support/sitRun';

const person = (id: string, over: Partial<OfficePerson> = {}) =>
  base(id, { since: start, ...over });
const searching = { activity: 'searching', since: start - 30_000 } as const;
const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;
const at = (id: string, x: number, z: number): Spot => ({ ...coffee, id, x, z, pose: 'stand' });

// bodies on their own, stepped together
function crowdOf(...ids: string[]) {
  const bodies = ids.map((id) => new Body(id, standardLook(id, id)));
  let time = 0;
  return {
    bodies,
    stand(index: number, spot: Spot): void {
      bodies[index]!.aim(spot, spot.pose);
      bodies[index]!.settle(0);
    },
    run(seconds: number, each: () => void = () => {}): void {
      for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
        time += frame;
        for (const body of bodies) body.step(time, frame, bodies, null);
        each();
      }
    },
  };
}

// more people than desks
const full = () => Array.from({ length: 39 }, (_, index) => person(`p${10 + index}`));

describe('people without a place', () => {
  test('whoever_gets_a_desk_appears_at_it', () => {
    const room = office();
    const people = full();
    room.set(...people);
    const without = people.find((one) => !room.sim.figure(one.id))!;
    expect(room.sim.counts().working).toBe(38);

    room.set(...people.filter((one) => one !== people[0]));
    room.run(1);
    const figure = room.figure(without.id);
    expect(figure.seated).toBe(1);
    expect(figure.spot?.id).toBe(room.sim.deskOf(without.id));
    expect(figure.awake).toBeLessThan(1);
  });
});

describe('news with motion off', () => {
  test('a_new_person_is_drawn', () => {
    const room = office(false);
    room.set(person('backend'));
    room.run(1);
    room.set(person('backend'), person('tester'));
    expect(room.sim.still()).toBe(false);
    room.run(frame);
    expect(room.sim.still()).toBe(false);
    expect(room.figure('tester').awake).toBe(1);
  });

  test('a_bubble_shows_and_ends_after_its_time', () => {
    const room = office(false);
    room.set(person('backend'));
    room.run(1);
    room.sim.say('backend', 'Fertig.');
    expect(room.sim.still()).toBe(false);
    room.run(frame);
    room.set(person('backend', { hand: true }));
    room.run(frame);
    expect(room.figure('backend').speech).toBe('Fertig.');
    room.run(pace.speech);
    expect(room.figure('backend').speech).toBe('');
  });

  test('no_feeling_and_no_gesture_is_kept_for_later', () => {
    const room = office(false);
    room.set(person('backend'));
    room.run(frame);
    room.sim.feel('backend', false);
    room.sim.act('wave');
    room.sim.setMotion(true);
    room.run(1.5);
    expect(room.figure('backend').pose[Joint.lean]!).toBeLessThan(0.3);
    expect(room.figure('ceo').pose[Joint.armRightPitch]!).toBeGreaterThan(-1.5);
  });
});

describe('feelings and gestures', () => {
  test('a_gesture_shows_until_the_ceo_is_steered', () => {
    const room = office();
    room.set(person('backend'));
    room.sim.act('wave');
    room.run(1.5);
    const arm = () => room.figure('ceo').pose[Joint.armRightPitch]!;
    expect(arm()).toBeLessThan(-2);
    room.sim.steer({ x: 0, z: 1, run: false });
    room.sim.steer(null);
    room.run(1.5);
    expect(arm()).toBeGreaterThan(-1.5);
  });

  test('the_same_feeling_starts_over', () => {
    const room = office();
    room.set(person('backend'));
    const arm = () => room.figure('backend').pose[Joint.armLeftPitch]!;
    room.sim.feel('backend', true);
    room.run(2.2);
    const open = arm();
    room.sim.feel('backend', true);
    let furthest = 0;
    room.run(0.6, () => (furthest = Math.max(furthest, Math.abs(arm() - open))));
    expect(furthest).toBeGreaterThan(0.3);
  });
});

describe('what a person shows', () => {
  test('look_and_hand_follow_the_state', () => {
    const room = office();
    room.set(person('backend'));
    const look = { ...person('backend').look, hairTone: 0.9 };
    room.set(person('backend', { look, hand: true }));
    expect(room.figure('backend')).toMatchObject({ look, hand: true });
    expect(room.sim.counts()).toMatchObject({ working: 0, waiting: 1 });
  });

  test('new_people_light_up_over_a_moment', () => {
    const room = office();
    room.set(person('backend'));
    room.set(person('backend'), person('tester'));
    room.run(0.1);
    expect(room.figure('tester').awake).toBeLessThan(0.5);
    room.run(1.5);
    expect(room.figure('tester').awake).toBeGreaterThan(0.95);
  });

  test('a_desk_lights_only_when_its_owner_sits_and_works', () => {
    const room = office();
    room.set(person('backend', { activity: 'free' }), person('tester', searching));
    expect([...room.sim.active]).toEqual(['ceo']);
    room.set(person('backend', { activity: 'free' }), person('tester', { hand: true }));
    let onTheWayDown = 0;
    room.run(30, () => {
      const { seated } = room.figure('tester');
      if (seated === 1) return;
      if (seated > 0) onTheWayDown += 1;
      expect(room.sim.active.has('tester')).toBe(false);
    });
    expect(onTheWayDown).toBeGreaterThan(0);
    expect([...room.sim.active].sort()).toEqual(['ceo', 'tester']);
  });

  test('a_desk_stays_dark_for_somebody_free_who_finds_no_pause_spot', () => {
    const room = office();
    room.set(...Array.from({ length: 16 }, (_, i) => person(`p${10 + i}`, { activity: 'free' })));
    expect(room.sim.figures.some((figure) => figure.id !== 'ceo' && figure.seated === 1)).toBe(
      true,
    );
    expect([...room.sim.active]).toEqual(['ceo']);
  });

  test('talk_at_the_desk_stays_seated_and_looks_at_the_partner', () => {
    const room = office();
    const talking = (partner: string) => person('backend', { activity: 'talking', partner });
    const others = [person('dev-2', { role: 'dev-2' }), person('dev-4', { role: 'dev-4' })];
    room.set(talking('dev-2'), ...others);
    room.run(2);
    const figure = room.figure('backend');
    const head = () => figure.pose[Joint.headTurn]!;
    expect(figure.pose[Joint.height]!).toBeLessThan(-0.3);
    const first = head();
    room.set(talking('dev-4'), ...others);
    room.run(2);
    expect(Math.abs(first)).toBeGreaterThan(0.8);
    // dev-4 sits on the other side, the CEO behind on the side of dev-2
    expect(Math.sign(head())).toBe(-Math.sign(first));
    room.set(talking('ceo'), ...others);
    room.run(2);
    expect(Math.sign(head())).toBe(Math.sign(first));
  });

  test('the_ceo_walks_where_he_is_sent_at_his_own_pace', () => {
    const room = office();
    room.set(person('backend'));
    room.sim.walkTo(20, 8);
    let fastest = 0;
    room.run(8, () => (fastest = Math.max(fastest, room.figure('ceo').speed)));
    expect(fastest).toBeGreaterThan(pace.walk + 0.2);
  });

  test('the_ceo_sits_down_again_at_his_desk', () => {
    const room = office();
    room.set(person('backend'));
    room.sim.walkTo(10, 8);
    room.run(20);
    const chair = seats.find((seat) => seat.id === 'ceo')!;
    room.sim.walkTo(chair.x + 0.2, chair.z - 0.4);
    room.run(30);
    expect(room.figure('ceo').seated).toBe(1);
    expect(room.figure('ceo').spot?.id).toBe('ceo');
  });
});

describe('people among each other', () => {
  test('somebody_in_the_way_of_a_goal_is_waited_for_and_then_passed', () => {
    const crowd = crowdOf('a', 'b');
    crowd.stand(0, at('from', 4, 8));
    crowd.stand(1, at('in-the-way', 9.6, 8));
    const [walker] = crowd.bodies;
    walker!.aim(at('goal', 10, 8), 'stand');
    let stood = 0;
    crowd.run(14, () => {
      if (walker!.x > 8 && walker!.x < 9.5 && walker!.speed < 0.05) stood += frame;
    });
    expect(stood).toBeGreaterThan(0.5);
    expect(stood).toBeLessThan(pace.steadyPlace + 1);
    expect(walker!.spot?.id).toBe('goal');
  });

  test('nobody_sits_down_on_somebody_still_in_the_chair', () => {
    const crowd = crowdOf('a', 'b');
    const seat = seatNamed('planning-3');
    crowd.stand(0, seatSpot(seat));
    crowd.stand(1, at('from', 9, 2));
    const [sitter, next] = crowd.bodies;
    next!.aim(seatSpot(seat), 'rest');
    crowd.run(8);
    expect(next!.seated).toBe(0);
    sitter!.aim(at('away', 8, 2), 'stand');
    crowd.run(12);
    expect(next!.seated).toBe(1);
  });

  test('the_free_side_of_a_chair_is_taken_and_not_the_way_round_it', () => {
    const seat = seatNamed('backend');
    const sides = [local(seat, 0.6, -0.35), local(seat, -0.6, -0.35)];
    const behind = local(seat, 0.2, -1.6);
    for (const [index, side] of sides.entries()) {
      const crowd = crowdOf('a', 'b');
      crowd.stand(0, at('from', behind.x, behind.z));
      crowd.stand(1, at('beside', side.x, side.z));
      const [walker] = crowd.bodies;
      walker!.aim(seatSpot(seat), 'type');
      let across = 0;
      crowd.run(10, () => {
        if (walker!.seated > 0 && across === 0) across = walker!.x - seat.x;
      });
      expect(Math.sign(across)).toBe(index === 0 ? -1 : 1);
    }
  });

  test('two_who_meet_both_keep_to_their_right', () => {
    const crowd = crowdOf('a', 'b');
    crowd.stand(0, at('west', 4, 8));
    crowd.stand(1, at('east', 12, 8));
    const [east, west] = crowd.bodies;
    east!.aim(at('to-east', 12, 8), 'stand');
    west!.aim(at('to-west', 4, 8), 'stand');
    let apart = 0;
    crowd.run(9, () => {
      if (Math.abs(east!.x - west!.x) < 0.2) apart = east!.z - west!.z;
    });
    // who goes to +x has the right hand at +z
    expect(apart).toBeGreaterThan(0.35);
  });

  test('whoever_follows_keeps_his_distance', () => {
    const crowd = crowdOf('a', 'b');
    crowd.stand(0, at('one', 4, 8));
    crowd.stand(1, at('two', 4.05, 8.05));
    const [one, two] = crowd.bodies;
    one!.aim(at('end-one', 13, 8), 'stand');
    two!.aim(at('end-two', 13.6, 8), 'stand');
    let together = 0;
    // they are set down almost on top of each other, two seconds to sort that out
    crowd.run(2);
    crowd.run(10, () => {
      if (Math.hypot(one!.x - two!.x, one!.z - two!.z) < 0.3) together += frame;
    });
    expect(together).toBeLessThan(0.6);
    expect(one!.spot).not.toBeNull();
    expect(two!.spot).not.toBeNull();
  });

  test('somebody_standing_on_the_way_is_walked_round', () => {
    const crowd = crowdOf('a', 'b');
    crowd.stand(0, at('from', 4, 8));
    crowd.stand(1, at('standing', 8, 8));
    const [walker, standing] = crowd.bodies;
    walker!.aim(at('goal', 13, 8), 'stand');
    let closest = Infinity;
    crowd.run(12, () => {
      closest = Math.min(closest, Math.hypot(walker!.x - standing!.x, walker!.z - standing!.z));
    });
    expect(closest).toBeGreaterThan(0.3);
    expect(walker!.spot?.id).toBe('goal');
  });
});
