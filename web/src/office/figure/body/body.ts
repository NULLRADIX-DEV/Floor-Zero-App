import { pack, type Packed } from '../../scene/packed';
import { randomOf } from '../../random';
import { ceoId, type FigureLook } from '../../state';
import { addExtra } from './extras';
import { addHair, coveredBy } from './hair';
import { addHead } from './head';
import { addArms, addLegs, type Wear } from './limbs';
import { Body, type Tones } from './shape';
import { addTop } from './top';

const ceoDesk = 30;

// the desk number where there is one, so that each gets the watch and shoes of the look
function wearerOf(seedKey: string): number {
  if (/^\d+$/.test(seedKey)) return Number(seedKey);
  return seedKey === ceoId ? ceoDesk : Math.floor(randomOf(`wear:${seedKey}`)() * 6);
}

function wearOf({ top }: FigureLook, seedKey: string): Wear {
  const wearer = wearerOf(seedKey);
  const darkShoes = wearer % 2 === 1;
  return {
    shortSleeves: top === 'tee',
    watch: wearer % 3 === 0,
    shoes: darkShoes ? 0.1 : 0.72,
    laces: darkShoes ? 0.8 : 0.2,
  };
}

function tonesOf({ skin, hairTone, cloth }: FigureLook): Tones {
  const light = cloth > 0.5;
  return {
    skin: skin * 0.9,
    // light hair is pressed down, else it glows
    hair: hairTone > 0.6 ? 0.3 + (hairTone - 0.6) * 0.75 : hairTone,
    cloth,
    trim: light ? cloth - 0.22 : cloth + 0.26,
    pants: light ? 0.15 : 0.34,
  };
}

export function buildBody(look: FigureLook, seedKey: string): Packed {
  const body = new Body();
  const tones = tonesOf(look);
  const wear = wearOf(look, seedKey);
  const brow = look.hairTone > 0.6 ? 0.3 : look.hairTone;
  addHead(body, tones.skin, brow, coveredBy(look.hair));
  addHair(body, look.hair, tones, randomOf(`person:${seedKey}`));
  addExtra(body, look.extra, tones);
  addTop(body, look.top, tones, look.width);
  addArms(body, tones, wear);
  addLegs(body, tones, look.width, wear);
  return pack(body.finish());
}
