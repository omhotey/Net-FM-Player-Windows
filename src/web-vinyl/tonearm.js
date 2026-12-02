/* Progress geometry adapted from NET FM Player 0.3.2, GPL-2.0-or-later.
   This clock uses station API timing, not verified ICY playback timing. */
(function (root) {
  // Windows adaptation of Android TonearmStateMachine and MetadataTiming:
  // freeze on pause, announce a buffered ICY change 900ms early, and return
  // over 650ms. The Windows player position is not an audio-output clock.
  function makeTonearmClock() {
    let key='', station='', progress=0, sample=-1, elapsed=0, duration=0, last=0;
    let running=false, confirmed=false, expected='', transition=null, waiting=false;
    const startReturn=now=>{transition={from:progress,start:now};waiting=true;};
    return function update(s, now) {
      const active=!!s.audibleState, nextKey=s.id&&s.trackKey?s.id+':'+s.trackKey:'', icy=!!s.positionFromPlayer;
      let changed=nextKey!==key;
      if(station!==s.id){station=s.id;key='';progress=0;sample=-1;elapsed=0;duration=0;running=false;confirmed=false;expected='';transition=null;waiting=false;changed=!!nextKey;}
      if(running && !icy && last)elapsed+=Math.max(0,now-last)/1000;
      last=now;
      const firstIcy=icy&&!confirmed;
      if(changed){
        if(key && !firstIcy && !transition && !waiting && active){expected=nextKey;startReturn(now);}
        key=nextKey;sample=-1;elapsed=0;duration=0;
        if(!transition){waiting=false;expected='';}
      }
      if(icy)confirmed=true;
      const ahead=s.upcomingTrackKey?s.id+':'+s.upcomingTrackKey:'';
      if(active && icy && ahead && ahead!==key && ahead!==expected && !transition){expected=ahead;startReturn(now);}
      if(s.trackSample!==sample || icy){sample=s.trackSample;duration=Math.max(0,Number(s.trackDuration)||0);const pos=Math.max(0,Number(s.trackElapsed)||0);elapsed=changed||icy?pos:Math.max(elapsed,pos);}
      running=active;
      if(transition){
        const t=Math.max(0,Math.min(1,(now-transition.start)/650)), ease=t*t*(3-2*t);
        progress=transition.from*(1-ease);
        if(t===1){transition=null;if(changed || (expected && key===expected)){waiting=false;expected='';}}
      } else if(waiting){
        if(expected && key===expected){waiting=false;expected='';}
        else if(changed){waiting=false;expected='';}
      }
      if(!transition && !waiting && duration>0){const target=Math.max(0,Math.min(1,elapsed/duration)); if(changed||firstIcy)progress=target;else progress=Math.max(progress,target);}
      return {progress,changed};
    };
  }
  // Same scene ratios and head-intersection geometry as Android TonearmGeometry.
  function tonearmBounds(scene){
    const thickness=Math.min(7,Math.max(5,scene*.016));
    function distance(angle,nearest){const a=angle*Math.PI/180, rot=(angle+8)*Math.PI/180, x=scene*(.82+.58*Math.cos(a)), y=scene*(.08+.58*Math.sin(a)), cx=scene*.5,cy=scene*.5;if(!nearest)return Math.hypot(x-cx,y-cy);const ux=Math.cos(rot),uy=Math.sin(rot),hw=scene*.58*.18/2,hh=thickness*3.2/2,dx=cx-x,dy=cy-y,along=Math.max(-hw,Math.min(hw,dx*ux+dy*uy)),across=Math.max(-hh,Math.min(hh,-dx*uy+dy*ux));return Math.hypot(x+along*ux-across*uy-cx,y+along*uy+across*ux-cy);}
    function search(predicate){let lo=76,hi=110;for(let i=0;i<24;i++){const mid=(lo+hi)/2;if(predicate(mid))hi=mid;else lo=mid;}return hi;}
    const outer=search(a=>distance(a,false)<=scene*(.98/2-.015));const inner=search(a=>distance(a,true)<=scene*(.4802/2+.004));return {outer,inner:Math.max(outer,inner)};
  }
  root.makeTonearmClock=makeTonearmClock;
  root.tonearmBounds=tonearmBounds;
  if(typeof module!=='undefined'){module.exports=makeTonearmClock;module.exports.tonearmBounds=tonearmBounds;}
})(typeof globalThis!=='undefined'?globalThis:this);
