// Virus Green: thin green lines on graphite, white signs. Own drawing after the picture approved by the owner on 2026-12-30.
// Sizes in px(..) are measured on that picture, 1672 x 941.
// node draw.cjs OUT_DIR [NAME ...]   (needs Chrome or Edge; each picture is rendered with a transparent background)
const fs=require('fs'),os=require('os'),path=require('path'),cp=require('child_process'),url=require('url');
const out=path.resolve(process.argv[2]||'../../client/Assets/Resources/Hud');
const browser=['C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe','/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'].find(fs.existsSync);
const green='#42c52f',light='#50cb48',dark='#161816',white='#ffffff';
const defs=`<defs>
<linearGradient id="edge" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7fae82"/><stop offset=".45" stop-color="#3f8f3c"/><stop offset="1" stop-color="#5a9c5c"/></linearGradient>
<linearGradient id="hot" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#5fd64c"/><stop offset="1" stop-color="#42bb31"/></linearGradient>
<linearGradient id="card" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#18201d"/><stop offset="1" stop-color="#0e1311"/></linearGradient>
<radialGradient id="knob" cx=".45" cy=".35" r=".8"><stop offset="0" stop-color="#8c8c8c"/><stop offset="1" stop-color="#7a7a7a"/></radialGradient>
<filter id="low" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="0" dy="1" stdDeviation="1.2" flood-color="#000" flood-opacity=".5"/></filter>
</defs>`;
const box=(w,h,s)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="${s}">`;
// A round button: the outer edge of the ring has the radius 46 in a field of 116, see Around() in Interface.cs. r is its radius on the picture.
// grow: how many times larger the sign is than it was drawn for.
const disk=(r,body,grow=1)=>{const w=5*46/r;return `<circle r="46.6" fill="none" stroke="#000" stroke-opacity=".32" stroke-width="2.4"/><circle r="${46-w/2}" fill="${dark}" fill-opacity=".90" stroke="${green}" stroke-width="${w}"/><g transform="scale(${46/r*grow})">${body}</g>`;};
const cross=(R,a,b,w,dot)=>`<g stroke="#fff" stroke-width="${w}">${[0,90,180,270].map(t=>`<path transform="rotate(${t})" d="M 0 ${-a} V ${-b}"/>`).join('')}</g><circle r="${dot}" fill="#fff"/>`;
const bullet=(x,y,w,h)=>{const t=h*.38;return `<g transform="translate(${x} ${y})" fill="#fff"><path d="M 0 ${t-1} C ${w*.1} ${t*.55} ${w*.4} ${t*.1} ${w/2} 0 C ${w*.6} ${t*.1} ${w*.9} ${t*.55} ${w} ${t-1} Z"/><rect y="${t}" width="${w}" height="${h-t-5.6}"/><rect y="${h-4.6}" width="${w}" height="4.6"/></g>`;};
// The sign of a biological danger, drawn by its public construction: circles of 15 and 10.5 around the middle.
let ids=0;
const bio=(size,c)=>{const n=ids++,at=d=>[0,120,240].map(a=>[d*Math.sin(a*Math.PI/180),-d*Math.cos(a*Math.PI/180)]);const dots=(d,r,f)=>at(d).map(p=>`<circle cx="${p[0]}" cy="${p[1]}" r="${r}" fill="${f}"/>`).join('');
  return `<g transform="scale(${size/50}) translate(0 2.6)"><mask id="m${n}" x="-30" y="-30" width="60" height="60" maskUnits="userSpaceOnUse">${dots(11,15,'#fff')}${dots(15,10.5,'#000')}<circle r="3" fill="#000"/>${[0,120,240].map(a=>`<g transform="rotate(${a})"><rect x="-2" y="-30" width="4" height="10" fill="#000"/><rect x="-.5" y="0" width="1" height="7" fill="#000"/></g>`).join('')}</mask>
<clipPath id="c${n}">${dots(15,9.5,'#fff')}</clipPath><rect x="-30" y="-30" width="60" height="60" fill="${c}" mask="url(#m${n})"/><circle r="11.5" fill="none" stroke="${c}" stroke-width="3.5" clip-path="url(#c${n})"/></g>`;};
const turn=`<path d="M -35.6 -10 A 37 37 0 0 1 32.4 -17.8" fill="none" stroke="#fff" stroke-width="6.4"/><path d="M 23.6 -14.4 L 38.6 -23.2 L 38.6 -9 Z" fill="#fff"/>`;
const sign=b=>[256,256,'-32 -32 64 64',b];
// The name of the game in own letters: strokes of one width, cut corners, leaning forward.
const abc={S:'M 22 3.5 H 7 L 3.5 7 V 10 L 6 12.5 H 19 L 21.5 15 V 18 L 18 21.5 H 2.5',H:'M 3.5 0 V 25 M 21.5 0 V 25 M 3.5 12.5 H 21.5',O:'M 7 3.5 H 18 L 21.5 7 V 18 L 18 21.5 H 7 L 3.5 18 V 7 Z',T:'M 0 3.5 H 22 M 11 3.5 V 25',Z:'M 1.5 3.5 H 20 V 5.5 L 3 19.5 V 21.5 H 22.5',N:'M 3.5 25 V 0 M 21.5 25 V 0 M 3.5 3 L 21.5 22',E:'M 22 3.5 H 3.5 V 21.5 H 22 M 3.5 12.5 H 20',A:'M 3.5 25 V 8 L 8 3.5 H 21.5 V 25 M 3.5 15.5 H 21.5',R:'M 3.5 25 V 3.5 H 18 L 21.5 7 V 11.5 L 18.5 14.5 H 3.5 M 13 14.5 L 21.5 25'};
const word=(t,c,x)=>[...t].map(q=>{const a=q===' '?'':`<path d="${abc[q]}" transform="translate(${x} 0)" fill="none" stroke="${c}" stroke-width="7" stroke-miterlimit="6"/>`;x+=q===' '?12:q==='T'?25:28;return a;}).join('');
// Eight wet drops on a glass, 4 x 2 cells: thin in the middle, thick at the edge, with a glint; some run down.
function blood(){
  let seed=11;const any=(a,b)=>{seed=(seed*16807)%2147483647;return a+(b-a)*seed/2147483647;};
  let out=`<defs><filter id="wet" x="0" y="0" width="1024" height="512" filterUnits="userSpaceOnUse" color-interpolation-filters="sRGB">
<feTurbulence type="fractalNoise" baseFrequency=".022" numOctaves="3" seed="4" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="17" xChannelSelector="R" yChannelSelector="G" result="d"/>
<feGaussianBlur in="d" stdDeviation="5" result="b"/><feColorMatrix in="b" values="1 0 0 0 0  0 1 0 0 0  0 0 1 0 0  0 0 0 24 -10" result="shape"/>
<feGaussianBlur in="shape" stdDeviation="7" result="h"/><feColorMatrix in="h" values="0 0 0 0 .30  0 0 0 0 .012  0 0 0 0 .014  0 0 0 -1.5 1.72" result="rim"/><feComposite in="rim" in2="shape" operator="in" result="edge"/>
<feSpecularLighting in="h" surfaceScale="9" specularConstant="1.0" specularExponent="34" lighting-color="#ffe9e2" result="sp"><feDistantLight azimuth="235" elevation="52"/></feSpecularLighting><feComposite in="sp" in2="shape" operator="in" result="glint"/>
<feFlood flood-color="#8a0d0e" flood-opacity=".80"/><feComposite in2="shape" operator="in" result="body"/><feMerge><feMergeNode in="body"/><feMergeNode in="edge"/><feMergeNode in="glint"/></feMerge></filter></defs><g filter="url(#wet)" fill="#fff">`;
  for(let c=0;c<8;c++){
    const x=c%4*256+128,y=(c>>2)*256+(c%3==1?92:122),r=any(38,56);out+=`<ellipse cx="${x}" cy="${y}" rx="${r}" ry="${r*any(.86,1.1)}"/>`;
    for(let i=0;i<5;i++){const a=any(0,6.283),d=r*any(.75,1.05),q=r*any(.22,.46);out+=`<circle cx="${x+d*Math.cos(a)}" cy="${y+d*Math.sin(a)}" r="${q}"/>`;}
    for(let i=0;i<7;i++){const a=any(0,6.283),d=Math.min(96,r*any(1.35,2)),q=any(3.5,9);out+=`<circle cx="${x+d*Math.cos(a)}" cy="${y+Math.min(d,82)*Math.sin(a)}" r="${q}"/>`;}
    if(c%3==1){const dx=any(-14,14),l=any(70,96);out+=`<path d="M ${x+dx-9} ${y+r*.6} L ${x+dx-4} ${y+r*.6+l*.7} L ${x+dx+4} ${y+r*.6+l*.7} L ${x+dx+9} ${y+r*.6} Z"/><circle cx="${x+dx}" cy="${y+r*.6+l*.75}" r="9.5"/>`;}
  }
  return out+'</g>';
}
const FRAME=`<path fill="#0b0f0e" fill-rule="evenodd" d="M 0 0 H 96 V 96 H 0 Z M 20 3 H 76 Q 93 3 93 20 V 76 Q 93 93 76 93 H 20 Q 3 93 3 76 V 20 Q 3 3 20 3 Z"/><rect x="3" y="3" width="90" height="90" rx="17" fill="none" stroke="#4fae48" stroke-width="2.2"/>`;
const list={
 Eye:[...sign('<path d="M -27 0 Q 0 -30 27 0 Q 0 30 -27 0 Z" fill="none" stroke="#fff" stroke-width="4.6" stroke-linejoin="round"/><circle r="8.6" fill="#fff"/>')],
 Boot:[...sign('<path d="M -20 -25 H 0 V -7 C 4 -1 10 1 17 3 C 24 5 27 9 27 15 H -20 Z" fill="#fff"/><path d="M -20 19 H 27 V 22 Q 27 25 24 25 H 12 V 22.5 H 3 V 25 H -17 Q -20 25 -20 22 Z" fill="#fff"/><path d="M 0 -17 H -8 M 1 -8 H -7" stroke="#161816" stroke-width="3"/>')],
 Clock:[...sign('<circle r="24" fill="none" stroke="#fff" stroke-width="4.8"/><path d="M 0 -14 V 0 L 10 8" fill="none" stroke="#fff" stroke-width="4.8" stroke-linecap="round" stroke-linejoin="round"/>')],
 Fire:[512,512,'-58 -58 116 116',disk(131,`<circle r="62.5" fill="none" stroke="#fff" stroke-width="9"/>${cross(0,87,36,9.6,14.5)}`)],
 FireOn:[512,512,'-58 -58 116 116',`<circle r="45" fill="none" stroke="#7af060" stroke-width="2.6"/>`],
 Reload:[512,512,'-58 -58 116 116',disk(132,turn+`<g transform="rotate(180)">${turn}</g>`+bullet(-7.6,-25,15.2,48),2.2)],
 Aim:[512,512,'-58 -58 116 116',disk(98,`<g transform="translate(-2 -1.7)"><circle r="24.2" fill="none" stroke="#fff" stroke-width="5"/>${cross(0,31,14,4,5.3)}<path d="M 18 18 L 30 30" stroke="#fff" stroke-width="6.6"/></g>`,1.75)],
 Kit:[512,512,'-58 -58 116 116',disk(132,`<path d="M -12.6 -18 V -26 A 5 5 0 0 1 -7.6 -31 H 7.4 A 5 5 0 0 1 12.4 -26 V -18" fill="none" stroke="#fff" stroke-width="4.8"/><rect x="-30.4" y="-20.2" width="60.5" height="46.2" rx="5.5" fill="#fff"/><path d="M -.2 -10 V 16.8 M -13.6 3.4 H 13.2" stroke="${dark}" stroke-width="9"/>`,2.2)],
 Badge:[192,192,'-58 -58 116 116',disk(26,'')],
 On:[512,512,'-58 -58 116 116',`<circle r="44" fill="none" stroke="#7af060" stroke-width="3.8"/>`],
 Arc:[256,256,'-58 -58 116 116',`<path d="M -7.2 -43.5 A 44.1 44.1 0 0 1 7.2 -43.5" fill="none" stroke="#fff" stroke-width="4.2"/>`],      // one of 20 pieces of the ring of a reload
 Pause:[384,336,'0 0 96 84',`<rect x="2.6" y="2.6" width="90.8" height="78.8" rx="17" fill="${dark}" fill-opacity=".90" stroke="${green}" stroke-width="3.4"/><g fill="#fff"><rect x="31.4" y="23.6" width="11.8" height="36.8"/><rect x="54.6" y="23.6" width="11.8" height="36.8"/></g>`],
 Stick:[512,512,'-58 -58 116 116',disk(127,[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M 0 -105 L 13.4 -87.4 H -13.4 Z" fill="#fff"/>`).join(''))],
 Knob:[256,256,'-58 -58 116 116',`<circle r="46" cy="2.4" fill="#000" fill-opacity=".34" filter="url(#low)"/><circle r="46" fill="url(#knob)"/><circle r="45" fill="none" stroke="#a5a5a5" stroke-width="1.6"/>`],
 // the panels in the size of the picture, 440 x 68 and so on, with a field of 4 around
 Health:[1344,228,'-4 -4 448 76',`<path d="M 17 1.2 H 420 Q 439.4 1.2 438.6 19 L 436.4 50 Q 434 66.8 417 66.8 H 17 Q 1.2 66.8 1.2 50 V 18 Q 1.2 1.2 17 1.2 Z" fill="${dark}" fill-opacity=".90" stroke="url(#edge)" stroke-width="2.4"/><path d="M 48.4 10.4 V 59.2 M 24 34.8 H 72.8" stroke="#3fca28" stroke-width="15.4"/>`],
 Segment:[220,128,'0 0 55 32',`<path d="M 10 .6 H 54.6 L 46.6 31.4 H .4 Z" fill="#fff"/>`],
 Ammo:[824,234,'-4 -4 274.7 78',`<path d="M 17 1.2 H 259 Q 266.6 1.2 264.4 8 L 245.6 56 Q 241.4 67.8 228 67.8 H 17 Q 1.2 67.8 1.2 51 V 18 Q 1.2 1.2 17 1.2 Z" fill="${dark}" fill-opacity=".90" stroke="url(#edge)" stroke-width="2.4"/>`],
 Rounds:[208,188,'0 0 52 47',bullet(.6,.6,13.4,45.8)+bullet(19.1,.6,13.4,45.8)+bullet(37.6,.6,13.4,45.8)],
 Title:[1512,368,'-4 -4 378 92',`<path d="M 3.6 2 H 366.4 L 303.4 82 H 66.6 Z" fill="${dark}" fill-opacity=".90" stroke="${green}" stroke-width="4"/>`],
 Bio:[512,512,'-32 -32 64 64',bio(62,white)],
 Plate:[192,192,'0 0 96 96',`<rect x="3" y="3" width="90" height="90" rx="17" fill="url(#card)" fill-opacity=".92" stroke="#3c9a38" stroke-width="2.2"/>`],      // nine slices
 PlateHot:[192,192,'0 0 96 96',`<rect x="2" y="2" width="92" height="92" rx="17" fill="url(#hot)" stroke="#7be468" stroke-width="1.6"/>`],
 Bar:[512,48,'0 0 256 24',`<rect width="256" height="24" rx="5" fill="#fff"/>`],
 Cross:[256,256,'-32 -32 64 64',`<g fill="none"><g stroke="#000" stroke-opacity=".42" stroke-width="6.2">${[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M 0 -31.6 V -13.4"/>`).join('')}</g><g stroke="#fff" stroke-width="4.4">${[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M 0 -30.6 V -14.4"/>`).join('')}</g></g>`],
 Glow:[512,256,'0 0 256 128',`<defs><radialGradient id="g" cx=".5" cy=".5" r=".72"><stop offset=".48" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#fff"/></radialGradient></defs><rect width="256" height="128" fill="url(#g)"/>`],
 // the lock of a closed weapon: the bow is a separate picture, it jumps up when the lock opens
 Shackle:[256,256,'-58 -58 116 116',`<path d="M -17 8 V -22 A 17 17 0 0 1 17 -22 V 8" fill="none" stroke="#fff" stroke-width="8"/>`],
 Lock:[256,256,'-58 -58 116 116',`<rect x="-30" y="-6" width="60" height="46" rx="8" fill="#fff"/><circle cy="13" r="5.4" fill="${dark}"/><rect x="-2.3" y="14" width="4.6" height="13" rx="2" fill="${dark}"/>`],
 // white signs of the menu
 Gift:sign(`<g fill="#fff"><path d="M -21 -9 H -2 V 0 H -21 Z M 2 -9 H 21 V 0 H 2 Z M -18 3.4 H -2 V 23 H -18 Z M 2 3.4 H 18 V 23 H 2 Z"/></g><path d="M 0 -11 C -5 -25 -17 -23 -14 -15 C -12.6 -11.4 -6 -11 0 -11 C 6 -11 12.6 -11.4 14 -15 C 17 -23 5 -25 0 -11" fill="none" stroke="#fff" stroke-width="3.4"/>`),
 User:sign(`<circle cy="-10.6" r="10.6" fill="#fff"/><path d="M -20 22 V 16 C -20 8 -14 3.6 -7 3.6 H 7 C 14 3.6 20 8 20 16 V 22 Z" fill="#fff"/>`),
 Gear:sign(`<path fill="#fff" fill-rule="evenodd" d="${Array.from({length:8},(_,i)=>{const p=(a,r)=>`${(r*Math.cos((i*45+a)*Math.PI/180)).toFixed(2)} ${(r*Math.sin((i*45+a)*Math.PI/180)).toFixed(2)}`;return (i?'L ':'M ')+p(-13,17.4)+' L '+p(-9.5,23)+' L '+p(9.5,23)+' L '+p(13,17.4);}).join(' ')} Z M 7.6 0 A 7.6 7.6 0 1 0 -7.6 0 A 7.6 7.6 0 1 0 7.6 0 Z"/>`),
 Play:sign(`<path d="M -13 -17.5 L 17 0 L -13 17.5 Z" fill="#fff" stroke="#fff" stroke-width="3" stroke-linejoin="round"/>`),
 Grid:sign([[-1,-1],[1,-1],[-1,1],[1,1]].map(([x,y])=>`<rect x="${x*13.4-10}" y="${y*13.4-10}" width="20" height="20" rx="3" fill="none" stroke="#fff" stroke-width="2.9"/>`).join('')),
 Target:sign(`<circle r="21" fill="none" stroke="#fff" stroke-width="2"/>${cross(0,28,16,1.9,2.6)}`),
 Bug:sign(`<g fill="#fff"><ellipse cy="7" rx="9" ry="14.5"/><circle cy="-13" r="6.6"/></g><g fill="none" stroke="#fff" stroke-width="2.7" stroke-linecap="round" stroke-linejoin="round">${[1,-1].map(s=>`<g transform="scale(${s} 1)"><path d="M 8 -1 L 17 -7 L 20 -15 M 9 7 H 22 M 8 14 L 17 18 L 20 26 M 3 -18 L 9 -26"/></g>`).join('')}</g>`),
 Star:sign(`<path fill="#fff" d="${Array.from({length:10},(_,i)=>{const r=i%2?10:24,a=(i*36-90)*Math.PI/180;return (i?'L ':'M ')+(r*Math.cos(a)).toFixed(2)+' '+(r*Math.sin(a)).toFixed(2);}).join(' ')} Z"/>`),
 Shield:sign(`<path d="M 0 -25 L 20 -17 V 0 C 20 13 10 21 0 26 C -10 21 -20 13 -20 0 V -17 Z" fill="none" stroke="#fff" stroke-width="3.6" stroke-linejoin="round"/><path d="M -9 1 L -2 8 L 10 -6" fill="none" stroke="#fff" stroke-width="3.6"/>`),
 Check:sign(`<path d="M -18 1 L -6 13 L 19 -13" fill="none" stroke="#fff" stroke-width="6"/>`),
 Next:sign(`<path d="M -7 -15 L 8 0 L -7 15" fill="none" stroke="#fff" stroke-width="5.6" stroke-linejoin="round"/>`),
 Speed:sign(`<path d="M -21 13 A 24 24 0 1 1 21 13" fill="none" stroke="#fff" stroke-width="3.8"/><path d="M -1 5 L 11 -11" stroke="#fff" stroke-width="4.4" stroke-linecap="round"/><circle cx="-1" cy="6" r="4.4" fill="#fff"/>`),
 Recoil:sign(`<path d="M -22 12 H 6 A 12 12 0 0 0 6 -12 H -13" fill="none" stroke="#fff" stroke-width="4.2"/><path d="M -10 -22 L -22 -12 L -10 -2 Z" fill="#fff"/>`),
 Rapid:sign(bullet(-22,-19,11,38)+bullet(-5.5,-19,11,38)+bullet(11,-19,11,38)),
 Loop:sign(`<g transform="scale(.62)">${turn}<g transform="rotate(180)">${turn}</g></g>`),
 Back:sign(`<path d="M 7 -15 L -8 0 L 7 15" fill="none" stroke="#fff" stroke-width="5.6" stroke-linejoin="round"/>`),
 Nest:sign(`<path d="M -24 4 C -24 24 24 24 24 4 Z" fill="#fff"/><g fill="none" stroke="#fff" stroke-width="3"><ellipse cx="-9" cy="-7" rx="7" ry="10"/><ellipse cx="9" cy="-7" rx="7" ry="10"/></g>`),
 Crown:sign(`<path d="M -23 -14 L -11 -2 L 0 -20 L 11 -2 L 23 -14 L 18 12 H -18 Z M -18 16 H 18 V 21 H -18 Z" fill="#fff"/>`),
 Flag:sign(`<path d="M -14 -25 V 25" stroke="#fff" stroke-width="4.4"/><path d="M -12 -22 H 20 L 12 -11 L 20 0 H -12 Z" fill="#fff"/>`),
 Day:sign(`<rect x="-21" y="-17" width="42" height="38" rx="5" fill="none" stroke="#fff" stroke-width="3.8"/><path d="M -21 -6 H 21 M -10 -24 V -12 M 10 -24 V -12" stroke="#fff" stroke-width="3.8"/><path d="M -9 7 L -2 14 L 10 1" fill="none" stroke="#fff" stroke-width="3.8"/>`),
 List:sign([-14,0,14].map(y=>`<circle cx="-19" cy="${y}" r="3.2" fill="#fff"/><path d="M -10 ${y} H 22" stroke="#fff" stroke-width="4.4"/>`).join('')),
 Brush:sign(`<path d="M 22 -23 L -3 2 L 3 8 L 24 -19 Z" fill="#fff"/><path d="M -6 5 C -16 4 -14 16 -24 19 C -14 26 2 22 0 11 Z" fill="#fff"/>`),
 Hand:sign(`<path d="M -12 24 L -20 4 C -21 0 -16 -2 -14 2 L -10 8 V -15 A 3 3 0 0 1 -4 -15 V -2 V -20 A 3 3 0 0 1 2 -20 V -2 V -17 A 3 3 0 0 1 8 -17 V -1 V -11 A 3 3 0 0 1 14 -11 V 10 L 9 24 Z" fill="#fff"/>`),
 Brace:[96,768,'0 0 48 384',`<path d="M 3 3 H 10 Q 22 3 22 16 V 176 Q 22 192 38 192 H 46 H 38 Q 22 192 22 208 V 368 Q 22 381 10 381 H 3" fill="none" stroke="#fff" stroke-width="3.4"/>`],
 // the picture of a card is square, this frame rounds its corners: outside is the colour of the page
 Frame:[192,192,'0 0 96 96',FRAME],
 Ring:[192,192,'0 0 96 96',`<rect x="3" y="3" width="90" height="90" rx="17" fill="none" stroke="#6fe05c" stroke-width="4"/>`],      // the chosen one
 FrameOff:[192,192,'0 0 96 96',FRAME.replace(FRAME.match(/stroke="[^"]+"/)[0],'stroke="#5d6660"')],      // a closed mission
 Chosen:[192,192,'0 0 96 96',`<rect x="4" y="4" width="88" height="88" rx="16" fill="none" stroke="#62d84f" stroke-width="7"/>`],      // the chosen mission
 Fade:[16,256,'0 0 16 256',`<defs><linearGradient id="f" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#050807"/><stop offset=".45" stop-color="#050807" stop-opacity=".62"/><stop offset="1" stop-color="#050807" stop-opacity="0"/></linearGradient></defs><rect width="16" height="256" fill="url(#f)"/>`],
 Locked:sign(`<path d="M -10.5 -3 V -11 A 10.5 10.5 0 0 1 10.5 -11 V -3" fill="none" stroke="#fff" stroke-width="4.6"/><path fill="#fff" fill-rule="evenodd" d="M -17 -4 H 17 Q 19 -4 19 -2 V 20 Q 19 23 16 23 H -16 Q -19 23 -19 20 V -2 Q -19 -4 -17 -4 Z M 0 4 A 3.6 3.6 0 0 0 -1.7 10.8 V 16 H 1.7 V 10.8 A 3.6 3.6 0 0 0 0 4 Z"/>`),
 StarO:sign(`<path fill="none" stroke="#fff" stroke-width="2.6" stroke-linejoin="round" d="${Array.from({length:10},(_,i)=>{const r=i%2?9:22,a=(i*36-90)*Math.PI/180;return (i?'L ':'M ')+(r*Math.cos(a)).toFixed(2)+' '+(r*Math.sin(a)).toFixed(2);}).join(' ')} Z"/>`),
 Info:sign(`<circle r="20" fill="none" stroke="#fff" stroke-width="3.4"/><circle cy="-9" r="2.8" fill="#fff"/><path d="M 0 -3 V 11" stroke="#fff" stroke-width="4.4"/>`),
 // the coin for 16..40 pixels: the same parts, without the small ones
 CoinS:[128,128,'-32 -32 64 64',`<circle r="30" fill="#17191a" stroke="#b9bdbe" stroke-width="4"/>${[45,135,225,315].map(a=>`<path transform="rotate(${a})" d="M -14 -20.2 A 24.6 24.6 0 0 1 14 -20.2" fill="none" stroke="#35c02c" stroke-width="4.2"/>`).join('')}${bio(35,'#e6e9e9')}`],
 Logo:[1860,240,'0 0 372 48',`<g transform="translate(24 24)">${bio(46,green)}</g><g transform="translate(62 11.5) skewX(-14)"><g>${word('SHOT ZONE',white,0)}</g><g>${word('AR',green,238)}</g></g>`],
 Spot:[512,512,'0 0 256 256',`<defs><radialGradient id="s"><stop offset="0" stop-color="#fff"/><stop offset=".35" stop-color="#fff" stop-opacity=".62"/><stop offset=".7" stop-color="#fff" stop-opacity=".16"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient></defs><rect width="256" height="256" fill="url(#s)"/>`],
 Drops:[1024,512,'0 0 1024 512',blood()]};      // the edges of the screen after a bite
fs.mkdirSync(out,{recursive:true});
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'hud-'));
const only=process.argv.slice(3);
const queue=Object.entries(list).filter(([name])=>!only.length||only.includes(name));
// Four windows of the browser side by side, each with its own profile.
function next(slot){
  const one=queue.shift();if(!one)return;
  const [name,[w,h,v,body]]=one,page=path.join(tmp,name+'.html'),file=path.join(out,name+'.png');
  fs.writeFileSync(page,`<!doctype html><style>html,body{margin:0;background:transparent}svg{display:block}</style>${box(w,h,v)}${defs}${body}</svg>`);
  const p=cp.spawn(browser,['--headless=new','--disable-gpu','--hide-scrollbars','--force-device-scale-factor=1','--default-background-color=00000000','--user-data-dir='+path.join(tmp,'profile'+slot),`--window-size=${w},${h}`,'--screenshot='+file,url.pathToFileURL(page).href],{stdio:'ignore'});
  const at=Date.now();
  return new Promise(done=>p.on('exit',done)).then(()=>{if(!fs.existsSync(file)||fs.statSync(file).mtimeMs<at-2000)throw new Error(name+' was not drawn');console.log(name,w+'x'+h);return next(slot);});
}
Promise.all([0,1,2,3].map(next)).then(()=>fs.rmSync(tmp,{recursive:true,force:true,maxRetries:5,retryDelay:300}));
