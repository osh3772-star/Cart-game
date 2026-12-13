// node Tools/tests/phone_controls.cjs
// Run the actual controller script in a fresh browser-like input fixture.
// No network, browser permissions, or physical vibration required.
const assert = require('node:assert/strict');
const {readFileSync} = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const directory = path.resolve(__dirname, '../../Assets/StreamingAssets/course03-controller');
const read = file => readFileSync(path.join(directory, file), 'utf8');
const page = read('controller.html');
assert.equal(read('index.html'), page, 'both entry points ship the same controls');
const code = page.match(/<script>([\s\S]+?)<\/script>/)[1];

function surface() {
  const listeners = {};
  return {
    classList: {add(){}, remove(){}, toggle(){}},
    style: {setProperty(){}}, setPointerCapture(){},
    getBoundingClientRect: () => ({left: 0, top: 0, width: 100, height: 100, bottom: 100}),
    addEventListener(type, listener) { (listeners[type] ||= []).push(listener); },
    fire(type, args = {}) {
      for (const listener of listeners[type] || []) listener({pointerId: 1, preventDefault(){}, ...args});
    },
  };
}

function run(search, supportsVibration) {
  const elements = {}, packet = [], pulses = [], timers = [];
  const window = surface(), document = surface(), el = id => elements[id] ||= surface();
  Object.assign(document, {documentElement: surface(), getElementById: el, hidden: false});
  let ws;
  class WebSocket {
    constructor() { ws = this; this.readyState = 1; }
    send(raw) { packet.push(JSON.parse(raw)); }
    receive(m) { this.onmessage({data: JSON.stringify(m)}); }
  }
  const app = {
    document, window, URLSearchParams, WebSocket, screen: {orientation: {angle: 0}},
    location: {host: 'localhost', protocol: 'https:', search},
    performance: {now: () => 1000}, localStorage: {getItem(){}, setItem(){}},
    Pad: {t(){}, item(){}, onChange(){}, lobby: {bind(){}, show(){}, hide(){}}},
    setTimeout(){}, setInterval(fn, ms){ timers.push({fn, ms}); },
    navigator: supportsVibration ? {vibrate: pattern => pulses.push(JSON.stringify(pattern))} : {},
  };
  vm.runInNewContext(code, app, {filename:'controller.html'});
  ws.onopen();
  assert.equal(packet[0].type, 'hello');
  ws.receive({type:'welcome', slot:2});
  assert.equal(timers.length, 1);
  assert.equal(timers[0].ms, 1000 / 30);
  const tick = timers[0].fn, last = () => packet.at(-1);
  assert.equal(last().steer, 0);
  for (const key of ['item', 'drift', 'lookback']) {
    const before = packet.length;
    el(key).fire('pointerdown');
    el(key).fire('pointerup', {pointerId:2});
    assert.equal(last()[key], true);
    el(key).fire('pointerup');
    assert.equal(last()[key], false);
    assert.equal(packet.length, before + 2);
  }
  el('accel').fire('pointerdown');
  el('brake').fire('pointerdown');
  assert.ok(last().brake && last().accel && last().throttle === -1);
  el('brake').fire('pointercancel');
  assert.equal(last().throttle, 1);
  el('accel').fire('lostpointercapture');
  assert.equal(last().throttle, 0);
  const steerAt = degrees => {
    // At beta=45 the roll seen by the tilt code is atan(sin(gamma)).
    const gamma = Math.asin(Math.tan(degrees * Math.PI / 180)) * 180 / Math.PI;
    window.fire('deviceorientation', {beta:45, gamma});
    tick();
    return last().steer;
  };
  assert.equal(steerAt(1.8), 0);
  assert.ok(Math.abs(steerAt(17.5) - Math.pow(.44 / .94, 1.4)) < .001);
  assert.equal(steerAt(-35), -1);
  el('invert').fire('click');
  assert.equal(steerAt(-35), 1);
  el('left').fire('pointerdown');
  assert.equal(last().steer, -1);
  assert.ok(last().digital);
  el('right').fire('pointerdown');
  assert.equal(last().steer, 0);
  el('right').fire('pointerup');
  el('left').fire('pointerup');
  el('center').fire('pointerdown');
  assert.equal(last().steer, 0);
  el('center').fire('pointerup');
  el('wheelBox').fire('pointerdown', {clientX:50, clientY:0});
  el('wheelBox').fire('pointermove', {clientX:100, clientY:50});
  el('wheelBox').fire('pointerup', {pointerId:2});
  tick();
  assert.ok(last().steer === 1 && !last().digital);
  el('wheelBox').fire('pointercancel');
  assert.equal(last().steer, 0);
  const gesture = packet.length;
  window.fire('devicemotion', {acceleration: {x:14,y:0,z:0}});
  window.fire('devicemotion', {acceleration: {x:22,y:0,z:0}});
  assert.equal(packet.length, gesture + 2);
  assert.ok(last().shk === 1 && last().shkG > 2 && last().shkX === 1);
  document.fire('pointerdown', {clientX:0,clientY:100,timeStamp:20,target:{closest:()=>null}});
  document.fire('pointermove', {clientX:15,clientY:25,timeStamp:135});
  assert.equal(last().flick, 1);
  assert.equal(last().flickX, .2);
  pulses.length = 0;
  ws.receive({type:'state', itemReady:true, trick:3, pulses:true});
  assert.equal(pulses.length, 0);
  ws.receive({type:'pulse', ms:1000, echo:true});
  assert.deepEqual(pulses, supportsVibration && !search ? ['[75,32,47]'] : []);
  el('drift').fire('pointerdown');
  window.fire('blur');
  assert.ok(last().cancel && !last().drift && last().steer === 0);
  const lost = packet.length;
  window.fire('devicemotion', {acceleration: {x:23,y:0,z:0}});
  tick();
  assert.equal(packet.length, lost);
  window.fire('focus');
  tick();
  assert.equal(packet.length, lost + 1);
  document.hidden = true;
  document.fire('visibilitychange');
  pulses.length = 0;
  ws.receive({type:'pulse', ms:40});
  assert.equal(pulses.length, 0);
  ws.onclose();
  assert.ok(packet.every((p,i)=> i === 0 || p.seq === i));
}
run('', true);
run('?rumble=0', true);
run('', false);
console.log('PHONE CONTROL PASS for controller.html and index.html, with vibration, muted and unsupported');
