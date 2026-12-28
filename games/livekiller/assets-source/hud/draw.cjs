// Original pictures of the HUD: dark glass, gold rings, leaf sprigs, dew and soap bubbles. Own drawing, no pictures of other games.
// node draw.cjs OUT_DIR [NAME ...]   (needs Chrome or Edge; each picture is rendered with a transparent background)
const fs=require('fs'),os=require('os'),path=require('path'),cp=require('child_process'),url=require('url');
const out=path.resolve(process.argv[2]||'../../client/Assets/Resources/Hud');
const browser=['C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe','/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'].find(fs.existsSync);
const defs=`<defs>
<linearGradient id="gold" x1="0" y1="0" x2=".75" y2="1"><stop offset="0" stop-color="#fff2c6"/><stop offset=".28" stop-color="#e2bd6c"/><stop offset=".52" stop-color="#93692c"/><stop offset=".74" stop-color="#e6c679"/><stop offset="1" stop-color="#7a5421"/></linearGradient>
<linearGradient id="thin" x1="0" y1="1" x2="1" y2="0"><stop offset="0" stop-color="#f6e2a6"/><stop offset=".5" stop-color="#a47a37"/><stop offset="1" stop-color="#f3dc9c"/></linearGradient>
<radialGradient id="glass" cx=".42" cy=".30" r=".85"><stop offset="0" stop-color="#5a5a36" stop-opacity=".62"/><stop offset=".55" stop-color="#2c2e18" stop-opacity=".70"/><stop offset="1" stop-color="#12130a" stop-opacity=".84"/></radialGradient>
<linearGradient id="slab" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a3920" stop-opacity=".80"/><stop offset=".5" stop-color="#211f12" stop-opacity=".84"/><stop offset="1" stop-color="#17150c" stop-opacity=".88"/></linearGradient>
<linearGradient id="leaf" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f4e39a"/><stop offset=".45" stop-color="#a9a14a"/><stop offset="1" stop-color="#5d6425"/></linearGradient>
<linearGradient id="leaf2" x1="1" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffedb0"/><stop offset=".5" stop-color="#cda149"/><stop offset="1" stop-color="#7f5c20"/></linearGradient>
<radialGradient id="bubble" cx=".5" cy=".5" r=".5"><stop offset="0" stop-color="#e8efe0" stop-opacity=".10"/><stop offset=".62" stop-color="#d5e6e2" stop-opacity=".20"/><stop offset=".84" stop-color="#b9cdd6" stop-opacity=".46"/><stop offset=".94" stop-color="#f3e9da" stop-opacity=".80"/><stop offset="1" stop-color="#fffdf4" stop-opacity=".95"/></radialGradient>
<linearGradient id="film" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffd9ef"/><stop offset=".35" stop-color="#b6f0e6"/><stop offset=".65" stop-color="#fff2b0"/><stop offset="1" stop-color="#c6bdff"/></linearGradient>
<radialGradient id="knob" cx=".40" cy=".32" r=".8"><stop offset="0" stop-color="#fdf6d8"/><stop offset=".45" stop-color="#cfc38e"/><stop offset="1" stop-color="#7d7343"/></radialGradient>
<filter id="soft" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="1.1"/></filter>
<filter id="drop" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="0" dy=".8" stdDeviation="1.0" flood-color="#000" flood-opacity=".55"/></filter>
</defs>`;
const ring=(r,w=2.3)=>`<circle r="${r}" fill="url(#glass)"/><circle r="${r}" fill="none" stroke="#1a1408" stroke-opacity=".55" stroke-width="${w+1.3}"/><circle r="${r}" fill="none" stroke="url(#gold)" stroke-width="${w}"/><circle r="${r-w*1.55}" fill="none" stroke="url(#thin)" stroke-width="${w*.30}" stroke-opacity=".9"/><path d="M ${-r*.70} ${-r*.42} A ${r*.82} ${r*.82} 0 0 1 ${r*.34} ${-r*.75}" fill="none" stroke="#fff8dc" stroke-opacity=".22" stroke-width="${w*1.5}" stroke-linecap="round" filter="url(#soft)"/>`;
const leaf=(x,y,l,a,g='leaf')=>{const w=l*.27;return `<g transform="translate(${x} ${y}) rotate(${a})"><path d="M0 0 C ${l*.22} ${-w*1.25} ${l*.68} ${-w*1.1} ${l} 0 C ${l*.66} ${w*.95} ${l*.24} ${w*1.05} 0 0 Z" fill="url(#${g})" stroke="#e9cf86" stroke-width=".55"/><path d="M0 0 Q ${l*.5} ${-w*.16} ${l*.93} 0" fill="none" stroke="#4e4a1a" stroke-opacity=".7" stroke-width=".5"/>${[.28,.46,.64].map(t=>`<path d="M ${l*t} ${-w*.08} l ${l*.12} ${-w*.55} M ${l*t} ${-w*.05} l ${l*.13} ${w*.48}" stroke="#4e4a1a" stroke-opacity=".4" stroke-width=".32" fill="none"/>`).join('')}</g>`;};
const dew=(x,y,r)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="url(#bubble)"/><circle cx="${x}" cy="${y}" r="${r*.95}" fill="none" stroke="url(#film)" stroke-opacity=".75" stroke-width="${r*.10}"/><path d="M ${x-r*.62} ${y-r*.18} A ${r*.66} ${r*.66} 0 0 1 ${x-r*.05} ${y-r*.66}" fill="none" stroke="#fff" stroke-width="${r*.20}" stroke-linecap="round" stroke-opacity=".95"/><circle cx="${x+r*.38}" cy="${y+r*.42}" r="${r*.12}" fill="#fff" fill-opacity=".8"/>`;
const stem=d=>`<path d="${d}" fill="none" stroke="#3b2a0c" stroke-opacity=".6" stroke-width="2.1" stroke-linecap="round"/><path d="${d}" fill="none" stroke="url(#gold)" stroke-width="1.35" stroke-linecap="round"/>`;
// The sprig that hugs the lower right edge of the fire button.
const sprig=stem('M 8 47.5 C 24 47 39 38 46 20')+leaf(46,21,17,-78)+leaf(43.4,28,13,-118,'leaf2')+leaf(41,31,15,-22)+leaf(35,38,12,-140,'leaf2')+leaf(31,40.5,15,14)+leaf(20,45.4,12,28,'leaf2')+dew(39,45,5.4);
const icon='fill="none" stroke="#f3e6bd" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round" filter="url(#drop)"';
const box=(w,h,s)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="${s}">`;
const small=i=>`<g>${ring(44,2.6)}${i}</g>`;
const slab=(x,y,w,h,r)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="url(#slab)" stroke="#1a1408" stroke-opacity=".6" stroke-width="4"/><rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="none" stroke="url(#gold)" stroke-width="2.1"/><rect x="${x+4}" y="${y+4}" width="${w-8}" height="${h-8}" rx="${r-4}" fill="none" stroke="url(#thin)" stroke-width=".7" stroke-opacity=".75"/>`;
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
const list={
 // the circle of a round button always has the radius 44..46 in a field of 116: see TouchLayout.Art
 Fire:[512,512,'-58 -58 116 116',ring(46,2.5)+dew(-2,-9,21)+dew(-20,16,10.5)+dew(-3,27,6)+sprig],
 FireOn:[512,512,'-58 -58 116 116',`<circle r="45" fill="#e9c365" fill-opacity=".34"/>`],
 Reload:[256,256,'-58 -58 116 116',small(`<g ${icon}><path d="M 24.5 -10.5 A 27 27 0 0 0 -22 -15.5 M -24.5 10.5 A 27 27 0 0 0 22 15.5"/><path d="M -22.5 -25 L -22 -15 L -12.5 -16.5 M 22.5 25 L 22 15 L 12.5 16.5"/></g><g transform="rotate(24)" filter="url(#drop)"><path d="M -5 12.5 V -4 C -5 -10 -2.5 -13.5 0 -15.5 C 2.5 -13.5 5 -10 5 -4 V 12.5 Z" fill="url(#gold)" stroke="#f3e6bd" stroke-width=".9"/><path d="M -5 -3 H 5" stroke="#5a3c12" stroke-width="1.1"/><rect x="-5.8" y="11.6" width="11.6" height="3" rx="1" fill="#e6c679"/></g>`)],
 Aim:[256,256,'-58 -58 116 116',small(`<g ${icon}><circle r="17"/><path d="M 0 -27 V -10 M 0 27 V 10 M -27 0 H -10 M 27 0 H 10"/></g><circle r="2.6" fill="#f3e6bd"/>`)],
 On:[256,256,'-58 -58 116 116',`<circle r="43" fill="#e9c365" fill-opacity=".42"/>`],
 Pause:[256,256,'-58 -58 116 116',small(`<g fill="#f3e6bd" filter="url(#drop)"><rect x="-13" y="-17" width="8.6" height="34" rx="2.4"/><rect x="4.4" y="-17" width="8.6" height="34" rx="2.4"/></g>`)],
 Stick:[512,512,'-58 -58 116 116',ring(46,2.3)+[0,90,180,270].map(a=>`<path transform="rotate(${a})" d="M 0 -38.5 L 4.6 -31 Q 0 -32.4 -4.6 -31 Z" fill="#eadfae" fill-opacity=".92"/>`).join('')+`<g transform="scale(-1 1)">${sprig}</g>`],
 Knob:[256,256,'-58 -58 116 116',`<circle r="44" fill="#000" fill-opacity=".35" cy="3" filter="url(#soft)"/><circle r="43" fill="url(#knob)" fill-opacity=".93"/><circle r="43" fill="none" stroke="url(#gold)" stroke-width="3"/><path d="M -28 -14 A 32 32 0 0 1 6 -31" fill="none" stroke="#fff" stroke-opacity=".6" stroke-width="5" stroke-linecap="round" filter="url(#soft)"/>`],
 // plaques: 4 pixels for one point of the screen
 Health:[1000,300,'0 0 250 75',slab(14,9,226,48,19)+stem('M 5 70 C 2 48 6 24 22 7')+leaf(7,34,17,-112)+leaf(9,26,15,-52,'leaf2')+leaf(5.5,48,15,-34)+leaf(20,8.5,17,-14)+leaf(5,58,13,-128,'leaf2')+dew(16,64,6.2)],
 Title:[1160,272,'0 0 290 68',`<g>${[1,-1].map(s=>`<g transform="translate(145 34) scale(${s} 1)">${stem('M 100 14 C 118 18 132 6 141 -8')}${leaf(110,14,17,-46)}${leaf(119,11,15,18,'leaf2')}${leaf(129,3,14,-62)}${dew(108,21,5.4)}</g>`).join('')}</g>`+slab(43,8,204,52,24)+`<path d="M 137 8 L 145 3.5 L 153 8 M 137 60 L 145 64.5 L 153 60" fill="none" stroke="url(#gold)" stroke-width="1.8"/>`],
 Plate:[192,192,'0 0 96 96',slab(4,4,88,88,16)],      // nine slices, border 48 px
 PlateHot:[192,192,'0 0 96 96',`<rect x="4" y="4" width="88" height="88" rx="16" fill="url(#gold)" fill-opacity=".96" stroke="#fff0c0" stroke-width="2"/><rect x="6" y="6" width="84" height="84" rx="14" fill="#f1d58c" fill-opacity=".45"/>`],
 Bar:[512,48,'0 0 256 24',`<defs><linearGradient id="b" x1="0" x2="0" y1="0" y2="1"><stop offset="0" stop-color="#fff"/><stop offset=".45" stop-color="#e2e2e2"/><stop offset="1" stop-color="#8f8f8f"/></linearGradient></defs><rect width="256" height="24" rx="12" fill="url(#b)"/>`],
 Cross:[256,256,'-32 -32 64 64',`<g fill="none" stroke-linecap="round"><g stroke="#1a1408" stroke-opacity=".5" stroke-width="3.4"><path d="M 0 -27 V -13 M 0 27 V 13 M -27 0 H -13 M 27 0 H 13"/><circle r="17" stroke-dasharray="19.7 7" stroke-dashoffset="-3.5"/></g><g stroke="#fff" stroke-width="1.7"><path d="M 0 -27 V -13 M 0 27 V 13 M -27 0 H -13 M 27 0 H 13"/><circle r="17" stroke-dasharray="19.7 7" stroke-dashoffset="-3.5"/></g></g><circle r="2.6" fill="#1a1408" fill-opacity=".5"/><circle r="1.7" fill="#fff"/>`],
 Glow:[512,256,'0 0 256 128',`<defs><radialGradient id="g" cx=".5" cy=".5" r=".72"><stop offset=".48" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#fff"/></radialGradient></defs><rect width="256" height="128" fill="url(#g)"/>`],
 // the lock of a closed weapon: the bow is a separate picture, it jumps up when the lock opens
 Shackle:[256,256,'-58 -58 116 116',`<g fill="none" stroke-linecap="butt"><path d="M -17 8 V -22 A 17 17 0 0 1 17 -22 V 8" stroke="#1a1408" stroke-opacity=".65" stroke-width="12.5"/><path d="M -17 8 V -22 A 17 17 0 0 1 17 -22 V 8" stroke="#8f9498" stroke-width="9.6"/><path d="M -19 8 V -22 A 19 19 0 0 1 12 -37" stroke="#f3f6f8" stroke-opacity=".85" stroke-width="2.2"/></g>`],
 Lock:[256,256,'-58 -58 116 116',`<rect x="-32" y="-8" width="64" height="50" rx="9" fill="#1a1408" fill-opacity=".6"/><rect x="-30" y="-6" width="60" height="46" rx="7.5" fill="url(#gold)"/><rect x="-26" y="-2" width="52" height="38" rx="5" fill="none" stroke="#fff2c6" stroke-opacity=".55" stroke-width="1.2"/><circle cy="12" r="6.6" fill="#20170a"/><path d="M -3 14 L -5 28 H 5 L 3 14 Z" fill="#20170a"/><path d="M -24 1 H 18" stroke="#fff" stroke-opacity=".45" stroke-width="2.4" stroke-linecap="round"/>`],
 Spot:[512,512,'0 0 256 256',`<defs><radialGradient id="s"><stop offset="0" stop-color="#fff"/><stop offset=".35" stop-color="#fff" stop-opacity=".62"/><stop offset=".7" stop-color="#fff" stop-opacity=".16"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient></defs><rect width="256" height="256" fill="url(#s)"/>`],
 Drops:[1024,512,'0 0 1024 512',blood()]};      // the edges of the screen after a bite
fs.mkdirSync(out,{recursive:true});
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'hud-'));
const only=process.argv.slice(3);
for(const [name,[w,h,v,body]] of Object.entries(list)){
  if(only.length&&!only.includes(name))continue;
  const page=path.join(tmp,name+'.html');
  fs.writeFileSync(page,`<!doctype html><style>html,body{margin:0;background:transparent}svg{display:block}</style>${box(w,h,v)}${defs}${body}</svg>`);
  const r=cp.spawnSync(browser,['--headless=new','--disable-gpu','--hide-scrollbars','--force-device-scale-factor=1','--default-background-color=00000000','--user-data-dir='+path.join(tmp,'profile'),`--window-size=${w},${h}`,'--screenshot='+path.join(out,name+'.png'),url.pathToFileURL(page).href],{encoding:'utf8'});
  if(!fs.existsSync(path.join(out,name+'.png')))throw new Error(name+': '+r.stderr);
  console.log(name,w+'x'+h);
}
fs.rmSync(tmp,{recursive:true,force:true});
