/* Progress geometry adapted from NET FM Player 0.3.2, GPL-2.0-or-later.
   This clock uses station API timing, not verified ICY playback timing. */
(function (root) {
  function makeTonearmClock() {
    let key='', sample=-1, position=0, duration=0, last=0, running=false, samplePosition=0, sampleTime=0;
    return function update(s, now) {
      if (running && last) position+=Math.max(0,now-last)/1000;
      last=now;
      const nextKey=s.id && s.trackKey ? s.id+':'+s.trackKey : '';
      const changed=nextKey!==key;
      if(changed){key=nextKey;position=0;duration=0;sample=-1;}
      if(s.trackSample!==sample){sample=s.trackSample;sampleTime=now;samplePosition=Math.max(0,Number(s.trackElapsed)||0);duration=Math.max(0,Number(s.trackDuration)||0);if(changed||s.audibleState)position=changed?samplePosition:Math.max(position,samplePosition);}
      if(s.audibleState&&!running&&duration>0)position=Math.max(position,samplePosition+Math.max(0,now-sampleTime)/1000);
      running=!!s.audibleState; position=Math.max(0,Math.min(position,duration||0));
      return {progress:duration>0?position/duration:0,changed:changed};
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
