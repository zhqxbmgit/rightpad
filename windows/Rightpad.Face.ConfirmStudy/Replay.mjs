// The module is extracted from the hash-checked previous replay, not from its input tables.
import { readFileSync, writeFileSync } from 'node:fs';
import { join, basename } from 'node:path';
import { pathToFileURL } from 'node:url';
import assert from 'node:assert/strict';

assert.equal(basename(process.cwd()),'synthetic');
const { makeFilter } = await import(pathToFileURL(join(process.cwd(),'Filter.mjs')));
function read(name) {
    const [header,...rows]=readFileSync(name+'.csv','utf8').trim().split(/\r?\n/).map(x=>x.split(','));
    return rows.map(row=>Object.fromEntries(header.map((k,i)=>[k,
        row[i]==='True'?true:row[i]==='False'?false:Number.isFinite(+row[i])?+row[i]:row[i]])));
}
function save(name,rows) {
    assert(rows.length);
    writeFileSync(name+'.csv',[Object.keys(rows[0]).join(','),...rows.map(r=>Object.values(r).join(','))].join('\n')+'\n',{flag:'wx'});
}
for(const side of ['Left','Right']) {
    for(const n of [1,2,3,6]) for(const suspicious of [false,true]) {
        const step=makeFilter();
        for(let i=0;i<n;i++) assert.equal(step(i*20,i*20+13,true,side,suspicious),
            i===0 && suspicious?'None':side);
        assert.equal(step(n*20,n*20+13,true,'None',false),'None');
    }
    for(const [at,now,ok] of [[50,62,true],[51,63,false],[20,63,false],[10,110,false]]) {
        const step=makeFilter();
        assert.equal(step(0,12,true,side,true),'None');
        assert.equal(step(at,now,true,side,false),ok?side:'None');
    }
    const step=makeFilter();
    step(0,11,true,side,true);
    assert.equal(step(18,29,false,'None',false),'None');
    assert.equal(step(36,47,true,side,true),'None');
    assert.equal(step(54,65,true,side,false),side);
    assert.throws(()=>step(54,69,true,side,false));
}
console.log('PASS direct 1/2/3/6-frame truth table, age, gap boundaries, duplicate, rearm');

// Apply the old filter to each independent stream in arrival order, with no labels.
const streams=new Map();
for(const f of read('frames')) {
    const key=f.id+'/'+f.source;
    if(!streams.has(key)) streams.set(key,{step:makeFilter(),frames:[]});
    const stream=streams.get(key);
    f.confirm=stream.step(f.at,f.now,f.usable,f.base,f.widening);
    assert(f.confirm==='None'||(f.confirm===f.base && f.usable));
    stream.frames.push(f);
}

// Independently recompute eligible spans as prefixes of contiguous raw lamp runs.
function intervals(frames) {
    const out=[];
    for(let i=0;i<frames.length;) {
        const first=frames[i];
        if(first.base==='None') {i++; continue;}
        assert(i===0||frames[i-1].base==='None');
        let end=i+1;
        while(end<frames.length && frames[end].base===first.base) end++;
        assert(end<frames.length && frames[end].base==='None');
        let cut=end;
        for(let k=i;k<end;k++) {
            const x=frames[k],p=frames[k-1];
            if(!x.usable||x.now-x.at>=100||k>i && (x.now-p.now>50||x.at-p.at>50)){
                cut=k;break;
            }
        }
        const start=i+Number(first.widening);
        for(let k=i;k<end;k++)
            assert.equal(frames[k].confirm,k>=start&&k<cut?first.base:'None');
        const stop=k=>Math.min(frames[k].now,frames[k-1].at+100);
        out.push({id:first.id,source:first.source,eye:first.base,frames:end-i,
            start:first.now,stop:stop(end),suspicious:+first.widening,
            confirmed:start<cut?frames[start].now:-1,confirmedStop:start<cut?stop(cut):-1,
            delay:start<cut?frames[start].now-first.now:-1,cut:+(cut<end)});
        i=end;
    }
    return out;
}
const segments=[];
for(const stream of streams.values()) {
    stream.runs=intervals(stream.frames);
    segments.push(...stream.runs);
}
save('runs',segments);

// Only the scorer sees the time and direction labels. A run owns a single onset.
const rows=[];
for(const label of read('labels')) for(const source of ['Original','Fixed']) {
    const {id,expected,index,on,open,end,fault,faultAt}=label;
    const {frames,runs}=streams.get(id+'/'+source);
    const positive=expected!=='None';
    const region=frames.filter(f=>f.at>=on&&f.at<open);
    const bucket=fault!=='None'?(index===0?'fault':'recovery'):positive?'target':'negative';
    const frame=frames.find(f=>f.at===faultAt);
    if(bucket==='fault'&&['Missing','Stale','Silence'].includes(fault))
        assert(frame.base==='None' && frame.confirm==='None');
    const row={...label,source,bucket,available:region.filter(f=>f.usable).length,total:region.length};
    for(const method of ['raw','one']) {
        const first=method==='raw'?'start':'confirmed', last=method==='raw'?'stop':'confirmedStop';
        const low=index===0?0:on;
        const events=runs.filter(r=>r[first]>=low&&r[first]<end);
        const t=events[0], start=t?.[first]??-1, stop=t?.[last]??-1;
        const hit=positive && t?.eye===expected && start>=on && start<open;
        const complete=hit&&events.length===1&&stop>=open&&stop<=open+50;
        const cross=runs.some(r=>r[first]>=0&&r[first]<end&&r[last]>end);
        const prior=runs.some(r=>r[first]>=0&&r[first]<on&&r[last]>on);
        const fields={n:events.length,start,stop,hit:+hit,clean:+(complete&&!cross&&!prior),
            wrong:+events.some(r=>r.eye!==expected),early:+events.some(r=>r[first]<on),
            late:+events.some(r=>r[first]>=open),earlyStop:+(hit&&stop<open),lateStop:+(hit&&stop>open+50),
            cross:+cross,prior:+prior,firstFrames:t?.frames??0,
            age:hit?start-on:-1,after:hit?stop-open:-1};
        for(const [k,v] of Object.entries(fields)) row[method+'_'+k]=v;
    }
    rows.push(row);
}
save('events',rows);
for(const source of ['Original','Fixed']) {
    const x=rows.filter(r=>r.source===source);
    assert.equal(segments.filter(r=>r.source===source).length,x.reduce((n,r)=>n+r.raw_n,0));
    assert.equal(segments.filter(r=>r.source===source&&r.confirmed>=0).length,x.reduce((n,r)=>n+r.one_n,0));
    for(const bucket of ['target','negative','fault','recovery']) {
        const list=x.filter(r=>r.bucket===bucket);
        if(!list.length) continue;
        const sum=k=>list.reduce((n,r)=>n+r[k],0);
        console.log(source,bucket,list.length,'usable',list.filter(r=>r.available).length,
            'hit',sum('raw_hit'),sum('one_hit'),'complete',sum('raw_clean'),sum('one_clean'),
            'wrong',sum('raw_wrong'),sum('one_wrong'),'earlyStop',sum('raw_earlyStop'),sum('one_earlyStop'));
    }
}
console.log('PASS independently recomputed',segments.length,'raw spans and scored',rows.length,'intervals');
