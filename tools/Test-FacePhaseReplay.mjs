// Post-hoc, read-only replay of four frozen synthetic series. No external inputs or writes.
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { join } from 'node:path';
import assert from 'node:assert/strict';

const root = String.raw`C:\rightpad-artifacts\test-results\20261227-face-phasestudy-r4\evidence`;
function checked(path, expected) {
    const data = readFileSync(path);
    assert.equal(createHash('sha256').update(data).digest('hex').toUpperCase(), expected);
    return data.toString('utf8').replace(/^\uFEFF/, '');
}
const files = JSON.parse(checked(join(root, 'reports.json'),
    '517EA3585C5E286F7B35C2861BC832A28EE7C0830B6C1FB58C75517AEA6F7AC3'));
function table(name) {
    const path = join(root, 'synthetic', name + '.csv');
    const { Hash } = files.find(f => f.Path === path);
    const [head, ...rows] = checked(path, Hash).trim().split(/\r?\n/).map(s => s.split(','));
    return rows.map(row => Object.fromEntries(head.map((key,i) => [key,row[i]])));
}

// A suspected reopening can only defer the leading edge by one sample.
// No stored event is emitted after the source turns off. Never backdate a decision.
function makeFilter() {
    let last = 'None', blocked = false, previous = -Infinity, receipt = -Infinity;
    return (at, now, usable, base, widening) => {
        const gap = at - previous > 50 || now - receipt > 50;
        assert(at > previous && now > receipt);
        previous = at;
        receipt = now;
        if (base === 'None') {
            last = 'None';
            blocked = false;
            return 'None';
        }
        if (!usable || now < at || now - at >= 100 ||
            (last !== 'None' && (gap || base !== last))) blocked = true;
        const wait = last === 'None' && widening;
        last = base;
        return blocked || wait ? 'None' : base;
    };
}

for (const [series, expected] of [
    [['Left','None'], ['None','None']],
    [['Right','Right','None'], ['None','Right','None']],
    [['Left','Right','None'], ['None','None','None']],
    [['Right','None','Left','Left'], ['None','None','None','Left']]
]) {
    const step = makeFilter();
    assert.deepEqual(series.map((side,i) => step(i*20,i*20+9,true,side,true)), expected);
}
for (const [at, now, usable] of [[55,60,true],[20,120,true],[20,29,false],[21,69,true]]) {
    const step = makeFilter();
    assert.equal(step(0,9,true,'Left',true),'None');
    assert.equal(step(at,now,usable,'Left',false),'None');
    assert.equal(step(at+20,now+20,true,'Left',false),'None');
}

for (const suite of ['dev','check','new','edge']) {
    const trials = new Map();
    for (const f of table(suite+'-frames')) {
        const key = f.source + '/' + f.id;
        if (!trials.has(key)) trials.set(key, { step:makeFilter(), last:'None', events:[] });
        const t = trials.get(key);
        const side = t.step(+f.ms,+f.now,f.usable==='True',f.Base,f.widening==='True');
        if (side !== 'None') assert.equal(side, f.Base);
        if (side !== t.last) {
            if (t.last !== 'None') t.events.at(-1).stop = +f.now;
            if (side !== 'None') t.events.push({side, start:+f.now});
            t.last = side;
        }
    }
    // Join labels after every decision has already been made.
    const labels = table(suite+'-events').filter(e => e.rule==='Base');
    assert.equal(trials.size, labels.length);
    for (const source of ['Original','Fixed']) {
        const stats = {suite,source,left:0,right:0,complete:0,earlyStop:0,lateStop:0,wrong:0,
            lost:0,delayed:0,delayMs:[],lateStarts:0};
        for (const e of labels.filter(e=>e.source===source)) {
            const {last,events} = trials.get(source+'/'+e.id);
            assert.equal(last,'None');
            assert(events.length <= +e.reports);
            const first = events[0];
            const hit = first && first.side===e.expected && first.start>=+e.on && first.start<+e.open;
            if (+e.hit && !hit) stats.lost++;
            if (events.some(x=>x.side!==e.expected)) stats.wrong++;
            if (events.some(x=>+e.open>0 && x.start>=+e.open)) stats.lateStarts++;
            if (!hit) continue;
            assert.equal(+e.hit,1);
            assert.equal(first.stop,+e.stop);
            assert(first.start>=+e.start);
            if (first.start!==+e.start) {
                stats.delayed++;
                stats.delayMs.push(first.start-e.start);
            }
            if (first.side==='Left') stats.left++;
            else stats.right++;
            if (first.stop<+e.open) stats.earlyStop++;
            else if (first.stop>+e.open+50) stats.lateStop++;
            else if (events.length===1) stats.complete++;
        }
        console.log(JSON.stringify(stats));
    }
}
