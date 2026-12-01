'use strict';
const assert=require('assert');
const make=require('./web-vinyl/tonearm');
const close=(a,b)=>assert.ok(Math.abs(a-b)<0.001,`${a} != ${b}`);
const clock=make();
const s={id:'station',trackKey:'icy:a',trackDuration:100,trackElapsed:20,trackSample:1,positionFromPlayer:true,audibleState:true,upcomingTrackKey:''};
close(clock(s,1000).progress,.2);
close(clock(s,4000).progress,.2); // An unchanged engine position must not move.
s.trackElapsed=30;close(clock(s,4100).progress,.3);
s.audibleState=false;close(clock(s,6000).progress,.3);
s.audibleState=true;s.upcomingTrackKey='icy:b';close(clock(s,6100).progress,.3);
assert.ok(clock(s,6425).progress<.3);
s.trackKey='icy:b';s.trackElapsed=0;s.trackDuration=80;s.upcomingTrackKey='';
close(clock(s,6750).progress,0);
s.trackElapsed=8;close(clock(s,6800).progress,.1);
const unmatched=make();
close(unmatched({...s,trackDuration:0,trackElapsed:0},100).progress,0);
console.log('PASS: position, freeze, buffered return, new track, unknown duration');
