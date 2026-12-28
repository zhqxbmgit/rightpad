import { readFileSync, writeFileSync } from 'node:fs';
import { basename, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import assert from 'node:assert/strict';

assert.equal(basename(process.cwd()),'synthetic');
const {makeFilter}=await import(pathToFileURL(join(process.cwd(),'Filter.mjs')));
const methods=['Base','One','Level','Wait','Own','Motion'];
function read(path){
    const [keys,...rows]=readFileSync(path+'.csv','utf8').trim().split(/\r?\n/).map(s=>s.split(','));
    return rows.map(r=>Object.fromEntries(keys.map((key,i)=>[key,r[i]==='True'?true:r[i]==='False'?false:
        r[i]!=='' && Number.isFinite(+r[i])?+r[i]:r[i]])));
}
function save(path,rows){
    writeFileSync(path+'.csv',[Object.keys(rows[0]).join(','),...rows.map(r=>Object.values(r).join(','))].join('\n')+'\n',{flag:'wx'});
}
function score(name){
    const samples=read(name+'-frames'),streams=new Map();
    for(const f of samples){
        if(!streams.has(f.id)) streams.set(f.id,{step:makeFilter(),list:[]});
        const stream=streams.get(f.id);
        f.Base=f.base;
        f.One=stream.step(f.at,f.now,f.usable,f.base,f.widening);
        if(!f.usable) assert(methods.every(m=>f[m]==='None'));
        stream.list.push(f);
    }
    const runs=[];
    for(const [id,{list}] of streams){
        for(const method of methods){
            let last;
            for(const [i,s] of list.entries()){
                if(last && (s[method]!==last.eye || s.now>=list[i-1].at+100)){
                    last.stop=Math.min(s.now,list[i-1].at+100);
                    runs.push(last);
                    last=null;
                }
                if(s[method]==='None') continue;
                if(!last) last={id,method,eye:s[method],capture:s.at,start:s.now,frames:0};
                last.frames++;
            }
            assert(!last,'truncated signal '+id+'/'+method);
        }
    }
    // Labels are only joined after processing the entire input.
    const labels=read(name+'-labels'),events=[];
    let prefixCount=0;
    for(const t of labels){
        const {id,group,index,on,open,end,expected}=t;
        const list=streams.get(id).list;
        if(t.link){
            const ref=labels.find(q=>q.group===t.link && q.lead===t.lead && q.pace===t.pace && q.light===t.light);
            const trim=a=>a.filter(f=>f.at<=t.until).map(({id,...x})=>x);
            assert.deepEqual(trim(list),trim(streams.get(ref.id).list));
            if(group==='Prefix') assert(list.some((x,i)=>x.at>t.until && i<streams.get(ref.id).list.length &&
                x.scoreL+x.scoreR!==streams.get(ref.id).list[i].scoreL+streams.get(ref.id).list[i].scoreR));
            prefixCount++;
        }
        const bucket=t.fault!=='None'?(index===0?'fault':'recovery'):
            t.link?'ambiguous':expected==='None'?'negative':'target';
        const focus=list.filter(s=>s.at>=on&&s.at<open);
        for(const method of methods){
            const stream=runs.filter(s=>s.id===id&&s.method===method);
            const x=stream.filter(s=>s.start>=(index===0?0:on)&&s.start<end);
            const first=x[0],start=first?.start??-1,stop=first?.stop??-1;
            const hit=first?.eye===expected && start>=on && start<open;
            const prior=+stream.some(s=>s.start<on&&s.stop>on);
            const cross=+stream.some(s=>s.start<end&&s.stop>end);
            const clean=hit&&x.length===1&&stop>=open&&stop<=open+50&&!prior&&!cross;
            events.push({...t,method,bucket,available:focus.filter(s=>s.usable).length,total:focus.length,
                n:x.length,start,stop,hit:+hit,clean:+clean,wrong:+x.some(s=>s.eye!==expected),
                early:+x.some(s=>s.start<on),late:+x.some(s=>s.start>=open),earlyStop:+(hit&&stop<open),
                lateStop:+(hit&&stop>open+50),cross,prior,age:hit?start-on:-1,after:hit?stop-open:-1,
                multi:x.filter(s=>s.frames>=2).length,atOpen:+x.some(s=>s.capture>=open)});
        }
    }
    assert.equal(prefixCount,name==='fresh'?24:0);
    assert.equal(events.reduce((n,e)=>n+e.n,0),runs.length);
    if(name==='public'){
        const prior=read(join(process.argv[3],'frames')).filter(r=>r.source==='Fixed');
        assert.equal(samples.length,prior.length);
        for(const [i,f] of prior.entries()) for(const k of Object.keys(f))
            if(k!=='source') assert.equal(samples[i][k],f[k],i+'/'+k);
        const old=read(join(process.argv[3],'events')).filter(r=>r.source==='Fixed');
        for(const [m,p] of [['Base','raw_'],['One','one_']]){
            const now=events.filter(t=>t.method===m);
            assert.equal(now.length,old.length);
            for(const [i,t] of old.entries())for(const key of Object.keys(t)){
                if(key.startsWith(p)&&key!==p+'firstFrames') assert.equal(now[i][key.slice(p.length)],t[key],key+'/'+i);
                if(!key.includes('_')&&key!=='source') assert.equal(now[i][key],t[key],key+'/'+i);
            }
        }
        console.log('PASS Fixed replay measurements, Base and One outcomes',prior.length,old.length);
    }
    save(name+'-runs',runs);
    save(name+'-events',events);
    for(const method of methods){
        const a=events.filter(x=>x.method===method);
        const sum=(bucket,k)=>a.filter(x=>x.bucket===bucket).reduce((n,x)=>n+x[k],0);
        console.log(name,method,'hit/clean',sum('target','hit'),sum('target','clean'),
            'negative intervals/multiframe',sum('negative','wrong'),sum('negative','multi'),
            'recovery',sum('recovery','hit'),'ambiguous',sum('ambiguous','wrong'));
    }
    console.log('PASS',name,'onsets',runs.length,'rows',events.length,'matched pairs',prefixCount);
}
score('public');
if(process.argv[2]==='--full')score('fresh');
