// metres, seconds, rates per second
export const pace = Object.freeze({
  walk: 1.35,
  stroll: 1.75,
  run: 3.9,
  speedUp: 2.4,
  slowDown: 2.8,
  brake: 9, // before furniture
  brakeRate: 15, // and its soft end
  stride: 3.8, // radians per metre
  runStride: 2.3, // radians per metre at run
  poseRate: 9,
  turnRate: 8,
  turnMost: 3.6, // radians per second a body turns
  turnUp: 24, // radians per second and second a turn gets quicker
  bend: 1.2, // metres per second a wish to go elsewhere counts against the momentum
  cameraRate: 6,
  labelRate: 12,
  labelRest: 0.5,
  dimRate: 5,
  lightRate: 5,
  sit: 2,
  riseRate: 4, // the feet come back to the chair before it rolls away
  viewChange: 1.5,
  cheer: 2.4,
  slump: 3.2,
  wave: 3.5,
  dance: 9,
  speech: 6,
  steadyPose: 0.6,
  steadyPlace: 2,
  longSearch: 20,
  longThought: 60,
  pauseSlot: 90,
  longestStep: 0.05,
  pingPong: 4.4, // radians per second of the swing
  punch: 1.5, // punches per second
  bagSwing: 6, // radians per second
  glowFade: 0.7,
  streamLength: 0.75, // seconds from the first to the last point
  streamFlight: 1.5, // seconds
  streamPerMetre: 0.045, // seconds
  streamWindow: 1, // seconds in which messages are counted
  frameRate: 60, // frames per second that stay on fast screens
  rateSlack: 1, // frames per second a measured rate may miss
  longGap: 0.5, // no frame for this long shows the present
  slowFrame: 0.02, // a frame that costs more lowers the quality
  quickFrame: 0.01, // a frame that costs less raises it
  stalledFrame: 0.2, // a frame that costs more does not count
  qualityWindow: 0.5, // frame costs are averaged over this
  qualityCalm: 5, // quick for this long goes up
  qualityHold: 2, // between two changes
  contextWait: 5, // for a lost picture to come back
  rateMiss: 1.15, // of the wanted interval, still keeps the rate
  boardEvery: 1, // between two numbers on the boards
  daylightEvery: 60, // between two looks at the sun
  clockWrap: 3600, // a shader clock starts over, so it keeps exact numbers
  lastStretch: 0.3, // metres per second that keep the end of a way from crawling
  shuffle: 0.05, // metres per second below which turning needs no step
  turnShuffle: 0.05, // radians per second below which the shoes just turn along
  faced: 0.3, // metres per second from which the way counts more than where somebody looks
  foresight: 0.45, // seconds in which a gain of speed goes on
  step: 0.38, // a foot that steps on its own
  stepHurry: 0.12, // seconds a step is shorter in a hurry
  stepCaught: 0.2, // a foot has left when the gait lets go of it
  stepReach: 2.5, // metres per second such a foot has for the way that is left
  stepAhead: 0.1, // seconds a foot looks ahead for its body
  stepAway: 75, // it is pushed out of the way of the other one
  stepRate: 20, // a foot follows a goal that changes
  heelRate: 30,
  soleRate: 25,
  feetOn: 27, // the legs are given to the feet
  feetOff: 13.5, // and back to the pose
  placing: 1, // seconds in which the feet step into the pose of a place
  crawl: 0.02, // metres per second that count as standing under the keys
  messageAge: 10, // seconds, older messages do not fly
  saveEvery: 1, // between two saves of the office
  stationWait: 15, // for a silent station, then it counts as trouble
});
