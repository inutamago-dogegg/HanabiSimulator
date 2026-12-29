'use strict';

// Bounds in screen-height units. Object layers are centered horizontally.
const panorama = (width, height, bottom, top, draw) =>
  ({width, height, left: -120, bottom, w: 240, h: top - bottom, draw});
const sprite = (size, w, h, draw) =>
  ({width: size, height: size * h / w, left: -w / 2, bottom: 0, w, h, draw});

const layers = {
  hills: panorama(4096, 512, 28, 58, hills),
  shore: panorama(8192, 512, 28, 43, shore),
  shore_lights: panorama(8192, 512, 28, 43, shoreLights),
  bank: panorama(8192, 1024, 0, 30, bank),
  reeds_left: sprite(1024, 30, 60, c => reeds(c, false)),
  reeds_right: sprite(1024, 30, 60, c => reeds(c, true)),
  figure_body: sprite(1024, 16, 16, body),
  figure_head: sprite(512, 8, 8, head),
  figure_arm: sprite(1024, 14, 14, arm),
  props: sprite(1024, 16, 8, props),
  duck: sprite(512, 6, 6, duck),
  sheet: {width: 2410, height: 1440, draw: sheet}
};

function drawLayer(c, name) {
  const layer = layers[name];
  c.save();
  if (name !== 'sheet') {
    c.scale(layer.width / layer.w, -layer.height / layer.h);
    c.translate(-layer.left, -layer.bottom - layer.h);
  }
  c.lineJoin = c.lineCap = 'round';
  layer.draw(c);
  c.restore();
}

function sheet(c) {
  function view(offset, width, height, personX) {
    c.save();
    c.translate(offset, 0);
    c.beginPath();
    c.rect(0, 0, width, height);
    c.clip();
    c.translate(width / 2, height);
    c.scale(height / 100, -height / 100);
    const edge = 50 * width / height;
    rect(c, '#091127', -edge, 0, edge * 2, 100);
    function put(name, x = 0, y = 0) {
      placed(c, x, y, 0, () => layers[name].draw(c));
    }
    put('hills');
    put('shore');
    put('shore_lights');
    put('duck', 10, 23);
    put('bank');
    const seat = slope(personX) - 1.15;
    put('props', personX - 14, seat + .45);
    put('figure_body', personX, seat);
    put('figure_head', personX - .25, seat + 13.5);
    put('figure_arm', personX + 2.1 + 7 - 100 * 14 / 1024, seat + 11.25 - 124 * 14 / 1024);
    put('reeds_left', -edge + 15);
    put('reeds_right', edge - 15);
    c.restore();
  }
  view(0, 1600, 900, -17);
  view(1600, 810, 1440, -4);
}

function hills(c) {
  const r = randomBrush(237);
  function ridge(color, points) {
    // Interpolate the broad silhouette, then break up the tree line at two scales.
    let d = 'M-120 27';
    let detail = 0, roll = 0;
    for (let i = 0; i < points.length - 1; i++) {
      const [a, b] = points[i], [x1, y1] = points[i+1];
      const prev = points[i-1] || points[i], next = points[i+2] || points[i+1];
      for (let x = a; x < x1; x += r(.12, .44)) {
        const t = (x-a)/(x1-a), s = 1-t;
        const y = b*s*s*(1+2*t) + y1*t*t*(1+2*s)
          + (x1-a)*t*s*(s*(y1-prev[1])/(x1-prev[0]) - t*(next[1]-b)/(next[0]-a));
        roll = roll*.92 + r(-.14,.14);
        detail = detail*.54 + r(-.11,.11);
        d += ' L' + x + ' ' + (y + roll + detail);
      }
    }
    path(c, fade(c, 28, 37, [[0,color+'00'],[.35,color+'77'],[1,color]]), d+' L121 27Z');
  }
  ridge('#16243a', [[-121,44],[-106,45],[-92,43],[-76,46],[-68,45],[-53,49],
    [-44,51],[-36,55],[-32,55.4],[-25,52],[-16,48],[-5,46],[5,42],[17,44],
    [24,43],[39,46],[55,42],[63,41],[79,45],[93,44],[111,47],[121,46]]);
  ridge('#0d1828', [[-121,39],[-99,42],[-89,40],[-74,41],[-58,38],[-43,40],
    [-31,39],[-22,41],[-14,40],[1,36],[12,37],[26,40],[41,38],[67,35],
    [81,39],[97,37],[114,41],[121,40]]);
}

const ink = '#070c14', slate = '#0b1320';
const orange = '#ffb45e', white = '#dfe8ff', red = '#ff5a3c';
// Eave centers, widths, eave heights. Lit houses come first.
const homes = [[-85,4.8,31.2], [-74,5.4,31.7], [-62,4,30.6], [-49,6,31.1], [-40,4.4,32], [-31,4,30.7], [-23,5,31.3], [-15,3.7,30.8], [-6,5.6,31.1], [30,4.9,30.6], [38,4.2,31.7], [46,5.3,31.1], [55,4.5,31.3], [77,5,30.8], [86,6,31.5], [-115,6,31], [-107,4.3,32], [-96,6,31.1], [-80,4.8,30.7], [-68,6,31.3], [-58,4.1,31.4], [-44.5,4.8,30.6], [-35.7,5.2,31.1], [-27,3.4,31.3], [-19,4.6,30.6], [-11,5,31.6], [-2,3.5,31.7], [34,4,31], [42,3.5,30.6], [50,4.6,30.8], [59,4,30.6], [72,6,31.5], [81,4.4,31.2], [95,5,32], [102,7,30.7], [107,4,31.1], [116,7,31.3]];
const lamps = [[-79,32.3],[-57,33],[-34,32.2],[-17.5,32.4],[-3,33.1],[7,32.6],[23,32.7],[82,32.3]];
const spans = [0, 14, 28, 42];
const lanternY = t => 32.85 - 2.7*t*(1-t) + .23*t;

function shore(c) {
  const r = randomBrush(6423);
  function tree(x, y, h, w) {
    const color = r() < .5 ? ink : slate;
    path(c, color, `M${x-.16} ${y} l.13 ${h*.76} .23 ${-h*.76}Z`);
    for (let i = 0; i < 30; i++) {
      const t = r(.25,.92);
      const dx = r(-1,1) * Math.sqrt(1-((t-.56)/.42)**2);
      oval(c, color, x+dx*w*.78, y+h*t, r(.12,.35)*w, r(.08,.18)*h, r(-1,1));
    }
  }
  for (let x = -121; x < 122; x += r(.5,3.6)) {
    tree(x,28,r(2, x>2 && x<40 ? 3.5 : 6.1),r(.5,2.7));
  }
  for (const x of [-91,-88,-55,-53,-50,-29,-12,48,50,53,57,65,74,90,111])
    tree(x,29,r(5,9),r(.85,2.1));

  for (const [x,w,y] of homes) {
    const h = r(.75,1.65);
    rect(c, slate, x-w*.45,28,w*.9,y-28);
    placed(c,x,y,0,()=>{
      c.scale(w,h);
      path(c,ink,'M-.59 0 Q-.44 .13 -.29 .94 L.29 .94 Q.43 .18 .59 .02 Q.14 -.12 -.59 0');
      rect(c,ink,-.32,.91,.64,.13);
      if (r()<.35) path(c,slate,'M-.35 0 L-.1 .84 .14 0Z');
    });
  }
  // Fire watch tower with an open bell chamber and a skirt below the gallery.
  placed(c,-25.1,28,0,()=>{
    path(c,ink,'M-1 0 L-.66 8.1 M1 0 L.66 8.1 M-.91 2 L.79 5.1 H-.79 L.91 2Z M-.63 6.7 H.63',.16);
    path(c,ink,'M-1.22 6.3 H1.22 L.8 5.6 H-.8Z M-1.31 8 L0 8.85 1.35 8Z M-.26 7.1 Q-.3 7.88 0 7.9 Q.32 7.8 .27 7.1Z');
    rect(c,ink,-.05,8.5,.1,1.2);
  });
  placed(c,52,29,0,()=>{
    rect(c,ink,-3,0,6,4.5);
    path(c,ink,'M-4.6 4 Q-2.8 4.1 -1.45 6.3 H1.45 Q2.85 4.08 4.6 4.1 Q2.9 3.35 0 4 Q-3 3.32 -4.6 4 M-2 6.25 Q0 6.07 2 6.25 L1.83 6.6 H-1.85Z');
    path(c,ink,'M-1.25 6.2 l-.7 1 M1.25 6.2 l.7 1',.17);
  });
  placed(c,58,28,0,()=>{
    path(c,ink,'M-1.6 0 L-1.38 6 M1.6 0 L1.38 6 M-1.94 4.7 H1.94 M0 4.7 V5.78',.26);
    path(c,ink,'M-2.45 6.3 Q0 5.87 2.45 6.3 L2.22 5.83 Q0 5.5 -2.22 5.83Z');
  });

  const poles = [[-113,35],[-94,34],[-72,35.6],[-60,34.2],[-43,35],[-32,33.7],[-14,34.6],[3,34],[26,34.8],[76,34.2],[93,35],[112,34]];
  poles.forEach(([x,y],i)=>{
    rect(c,ink,x-.075,28,.15,y-28);
    rect(c,ink,x-.59,y-.42,1.18,.1);
    if (!i || x===76) return;
    const [a,b] = poles[i-1];
    for (const offset of [0,.86])
      path(c,ink,`M${a} ${b-.35-offset} Q${(a+x)/2} ${(b+y)/2-r(1.6,3.2)-offset} ${x} ${y-.35-offset}`,.055);
  });
  for (const [x,y] of lamps) {
    rect(c,ink,x-.054,28,.108,y-28);
    rect(c,ink,x-.22,y+.04,.44,.09);
  }
  path(c,ink,'M-10 32.85 Q-5.5 31.615 -1 33.08',.065);
  for (const x of [-10,-1]) rect(c,ink,x-.06,28,.12,5.1);

  // Railway bridge. Its deck is where the Niagara sheet of fire falls from.
  rect(c,ink,-.6,36,43.2,.7);
  spans.forEach((x,i)=>{
    path(c,ink,`M${x-1.05} 28 h2.1 l-.36 8.2 h-1.38Z`);
    rect(c,ink,x-1.2,35.6,2.4,.42);
    if (!i) return;
    const a = spans[i-1], step = (x-a)/5;
    path(c,slate,`M${a} 36.6 L${a+step} 41.6 H${x-step} L${x} 36.6`,.36);
    for (let j=1; j<=4; j++) {
      const u = a+j*step;
      path(c,ink,`M${u} 36.6 V41.6 M${u} 41.6 L${u+(j<=2?step:-step)} 36.6`,.17);
    }
    path(c,slate,`M${a+2*step} 41.6 L${x-2*step} 36.6`,.12);
  });
  for (let x=-120; x<120; x+=r(.16,.6))
    oval(c,ink,x,28,r(.35,.9),r(.16,.52));
}

function shoreLights(c) {
  homes.slice(0,15).forEach(([x,w,y],i)=>{
    rect(c,i%4===1?white:orange,x+w*(i%2?.14:-.26),y-1.07,.43,.32);
  });
  lamps.forEach(([x,y],i)=>oval(c,i===2||i===5?orange:white,x,y,.135));
  for (let i=0; i<12; i++) {
    const t = i/11;
    oval(c,orange,-10+9*t,lanternY(t)-.21,.15,.215);
  }
  for (const x of [13,28]) oval(c,red,x,37,.16);
}

function slope(x) {
  const t = Math.max(0, Math.min(1, (x+52)/112));
  return 17 - 6*t*t*(3-2*t) + .19*Math.sin(x*.095) + .09*Math.cos(x*.17);
}

function grass(c, r, x, y, size, color) {
  const count = Math.floor(r(4,11));
  for (let j=0; j<count; j++) {
    const lean = r(-.94,1.2);
    leaf(c,color,x+r(-.19,.19)*size,y,lean*size,
      size*r(.38,1.28)*(1-.4*Math.abs(lean)),size*r(.05,.14),size*r(-.32,.32));
  }
}

function bank(c) {
  const r = randomBrush(8191);
  let d = 'M-121 -1';
  for (let x=-121; x<121; x+=r(.18,.69))
    d += ' L'+x+' '+(slope(x)+r(-.11,.12));
  path(c,fade(c,0,17,[[0,'#04070b'],[.33,'#04070b'],[1,'#080e16']]),d+' L122 -1Z');
  for (let x=-120; x<121; x+=r(.11,.53)) {
    const h = .35 + .25*Math.sin(.83*x) + r(.28,1.04);
    grass(c,r,x,slope(x)-.23,h,'#080e16');
  }
  for (let i=0; i<62; i++) {
    const x = r(-120,120), y = r(3,slope(x)-3), w = r(1.6,7);
    const color = r()<.46?'#0a1018':'#05080d';
    for (let a=-w; a<w; a+=r(.19,.64))
      grass(c,r,x+a,y,r(.61,2.4)*(1-.54*Math.abs(a/w)),color);
  }
}

function reeds(c, right) {
  const r = randomBrush(right ? 171 : 501);
  c.translate(right ? 15 : -15,0);
  if (right) c.scale(-1,1);
  const dark = '#04070c', mid = '#080e16';
  // Each stalk has its own control point. The foliage follows the actual curve.
  const stems = right
    ? [[-2,2,46,5,51],[1,5,32,13,40],[4,5,34,9,47],[7,11,27,20,31],[8,13,21,24,24]]
    : [[-1,2,39,10,44],[1,4,49,13,55],[6,5,31,11,37],[4,12,38,21,42],[10,15,24,23,28],[9,16,16,25,19]];
  for (const [base,mx,my,x,y] of stems) {
    const color = r()<.4 ? mid : dark;
    path(c,color,`M${base-.19} 0 Q${mx-.08} ${my} ${x} ${y} Q${mx+.12} ${my} ${base+.19} 0Z`);
    // The taper alone vanishes near the tip, so keep a thin axis up to the head.
    path(c,color,`M${base} 0 Q${mx} ${my} ${x} ${y}`,.13);
    for (let t=.17; t<.8; t+=r(.09,.19)) {
      const a = (1-t)**2*base + 2*t*(1-t)*mx + t*t*x;
      const b = 2*t*(1-t)*my + t*t*y;
      const dx = r()<.36 ? r(-8,-2) : r(2, Math.min(10,29-a));
      leaf(c,color,a,b,dx,r(-2,7),r(.26,.66),-dx*.29);
    }
    // Loose sprays, the lowest spikelets hang away from the axis.
    placed(c,x,y,r(-.53,-.13),()=>{
      const len = r(4,7.4);
      leaf(c,color,0,-.2,.6,len,.14,-.36);
      for (let i=0; i<26; i++) {
        const t = r(0,.95), side = r()<.5 ? -1:1;
        const spread = (1-t)*r(.44,2.1);
        const u = .6*t*t - .28*t*(1-t);
        leaf(c,color,u,t*len,side*spread,r(.62,2.55)*(1-.68*t),r(.14,.42),-side*.24);
      }
    });
  }
  for (let i=0; i<17; i++) {
    const x = r(-3,14), h = (1-x/32)*r(12,37);
    const count = Math.floor(r(3,7));
    for (let j=0; j<count; j++) {
      const dx = r(-9,Math.min(15,29-x));
      leaf(c,dark,x,0,dx,h*r(.44,1.04),r(.34,.96),-dx*r(.12,.59));
    }
  }
  // Morning glory winding back around a culm.
  placed(c,right?1:0,right?-4:0,right?.05:0,()=>{
    path(c,mid,'M2 0 Q11 21 7.2 25 C4 29 10 31 8 34 S7 39 10.8 40 Q13.9 41 12.5 43.6 Q12 44.5 11.4 43.6',.14);
    for (const [x,y,a,s] of [[7.7,23,-1,1],[6.85,27,.84,1.25],[8.06,31,-1.29,.95],[7.38,35.8,1.13,.8],[10,39.7,-.59,.72]]) {
      placed(c,x,y,a,()=>{
        c.scale(s,s);
        path(c,mid,'M0 0 Q-.2 .6 .1 1.5',.12);
        path(c,mid,'M.1 1.46 C-1.5 .18 -2.4 2 -.72 3.12 Q-.18 3.55 .14 4.52 C.42 3.24 2.2 3.02 1.71 1.65 Q1.33 .62 .1 1.46');
      });
    }
  });
}

// The small illustrations use a 1024-wide drawing grid, y down.
function grid(c, w, h) {
  c.translate(-w/2,h);
  c.scale(w/1024,-w/1024);
}

const skin = '#99645a', skinShade = '#673f42', indigo = '#243658', seam = '#14203b';
function body(c) {
  grid(c,16,16);
  // Raised knee behind the sleeve, hem turned under the seated hip.
  path(c,seam,'M476 675 Q587 537 675 510 Q764 462 805 525 C846 586 836 717 868 797 L908 881 Q884 914 762 917 L513 929Z');
  path(c,'#304568','M611 600 Q752 436 791 537 Q812 590 806 668 L792 785 Q748 660 711 628Z');
  path(c,skinShade,'M789 859 Q838 842 874 851 L927 878 Q954 896 933 906 L824 907Z');
  path(c,'#121729','M811 886 Q878 903 942 888 L951 917 Q882 931 814 912Z');
  path(c,skin,'M289 603 Q262 765 170 857 L100 886 Q65 904 73 915 L132 909 Q62 937 91 941 L164 924 Q110 957 151 951 L245 905 Q278 873 362 731 L384 661Z');
  path(c,skinShade,'M176 888 Q207 871 268 760 L310 633 L374 675 Q308 821 232 897 L183 919Z');
  path(c,skinShade,'M426 121 Q441 201 389 235 L509 326 L587 213 Q532 204 545 109Z');
  path(c,skin,'M442 134 Q459 224 506 248 L549 213 L529 130Z');
  const robe = 'M392 188 Q438 221 502 243 L562 191 Q613 210 674 275 Q707 317 715 433 L673 633 Q670 710 792 817 Q858 868 799 919 Q677 976 371 947 Q272 927 318 785 L370 650 L343 574 L315 734 Q224 709 181 654 Q242 568 249 413 Q249 295 314 250Z';
  path(c,indigo,robe);
  path(c,'#32476c','M252 463 Q244 304 319 250 L392 188 L487 250 Q371 252 327 351 L282 555 Q269 623 207 658 Q244 566 252 463 M564 208 Q718 263 691 415 L629 354Z');
  path(c,seam,'M330 345 Q293 569 217 657 L309 714 Q349 633 345 507 L381 602 L365 433 Q358 367 330 345 M380 724 Q302 850 388 893 Q513 950 796 884 Q743 952 418 945 Q266 938 328 796Z M626 366 Q659 441 567 526 L650 509Z');
  path(c,'#40567a','M384 187 L401 172 Q464 219 502 222 L555 175 L577 200 L508 261 Q439 248 384 187');
  path(c,seam,'M386 198 Q446 249 505 254 L568 199 M504 255 Q525 406 493 518 M195 643 Q237 685 313 699 M396 805 Q531 859 672 801',6);
  c.save();
  c.clip(new Path2D(robe));
  for (const [x,y,a] of [[302,306,.45],[433,336,-.7],[582,288,.9],[641,426,-.4],[386,484,.28],[260,562,-.41],[279,671,1],[358,790,-.6],[531,828,.57],[713,855,-.5],[624,750,.34],[470,921,-1.15],[762,553,.45],[748,680,-.65]]) {
    placed(c,x,y,a,()=>{
      const color = '#c0c7d4';
      oval(c,color,0,-8,5,5);
      path(c,color,'M0 -5 Q-2 17 3 37',4);
      for (const side of [-1,1]) {
        oval(c,color,side*17,-4,17,4.4,-side*.32);
        oval(c,color,side*14,6,14,3.6,side*.27);
      }
    });
  }
  c.restore();
  path(c,'#7d2537','M359 502 Q477 542 670 492 L674 636 Q514 691 350 640Z');
  path(c,'#ae3944','M358 505 Q516 547 669 492 L668 528 Q518 577 359 539Z');
  path(c,'#501c31','M380 634 L362 769 L473 740 L500 616 L546 786 L654 737 L579 593Z');
  path(c,'#a73241','M477 567 Q376 499 314 535 Q288 583 333 682 Q375 706 478 631 L534 625 Q606 675 678 643 Q709 560 661 512 Q615 496 519 571Z');
  path(c,'#711e34','M327 580 Q378 553 469 605 Q360 589 335 643Z M531 599 Q601 531 671 554 Q629 551 551 614Z');
  path(c,'#bf4650','M458 557 Q489 539 533 552 Q558 596 533 645 L470 654 Q447 611 458 557');
  const r = randomBrush(154);
  for(let x=254;x<855;x+=r(6,27)) grass(c,r,x,1010,r(56,142),'#060a10');
}

function head(c) {
  grid(c,8,8);
  path(c,skin,'M365 1024 L350 770 Q236 733 210 527 L803 478 Q795 711 670 778 L660 1024Z');
  path(c,skinShade,'M358 926 L349 739 L678 714 L666 897 Q568 843 517 941 Q433 879 358 926');
  oval(c,skin,215,609,68,105,-.24);
  oval(c,skin,815,584,62,101,.22);
  path(c,skinShade,'M189 591 Q176 535 212 568 L236 637 M833 610 Q858 545 823 553',17);
  path(c,'#0c101e','M214 595 Q85 339 273 195 L210 205 Q282 127 421 125 Q469 70 438 30 Q507 61 512 117 Q596 34 679 77 Q613 80 593 123 C813 122 907 348 840 493 L887 459 Q877 523 801 569 L776 723 L752 681 Q728 803 651 838 L661 792 Q598 860 540 875 L551 839 Q485 885 432 881 L453 853 Q376 857 311 803 L340 807 Q259 758 246 666 L230 727Z');
  path(c,'#181e31','M176 449 Q176 142 496 143 Q371 182 323 283 Q408 201 528 195 Q401 243 317 420 L328 339 Q247 392 247 551 L225 444 L193 488Z M522 157 Q791 101 840 410 Q773 294 689 270 L747 350 Q672 247 522 157 M334 711 Q436 797 572 732 Q448 823 334 711');
  path(c,'#080c17','M307 673 Q317 806 246 850 Q269 818 256 777 M706 699 Q736 784 815 799 Q762 807 705 769 M222 427 Q140 388 112 446 Q136 416 222 472');
}

function arm(c) {
  grid(c,14,14);
  // Handle and ribs share a single origin below the paper.
  placed(c,401,684,.68,()=>{
    path(c,'#875936','M-12 167 L-10 -285 H10 L12 166 Q0 173 -12 167');
    rect(c,'#b38a54',-7,-231,6,392);
    const paper = 'M0 -115 C-91 -169 -301 -134 -287 -400 C-282 -562 -169 -659 -15 -687 C152 -690 277 -584 291 -427 C307 -215 174 -165 0 -115Z';
    path(c,'#8c795f',paper,12);
    path(c,'#c8c2ae',paper);
    c.save();
    c.clip(new Path2D(paper));
    for (const a of [-.89,-.64,-.42,-.21,0,.22,.43,.66,.9])
      path(c,'#836e492e',`M0 -60 L${760*Math.sin(a)} ${-60-760*Math.cos(a)}`,3);
    placed(c,-20,-409,-.31,()=>{
      path(c,'#ad3633','M-88 -33 Q-74 -121 23 -114 Q-16 -84 12 -56 M-42 46 Q-21 140 44 137 L23 59 M92 4 Q169 -99 230 -82 Q216 -19 157 4 Q214 18 231 93 Q165 88 95 21');
      path(c,'#c74636','M-160 11 C-165 -49 -98 -96 -18 -65 Q55 -42 121 -4 L132 22 Q76 11 16 49 C-69 102 -153 62 -160 11');
      path(c,'#872b32','M-63 -34 Q-16 -9 -11 52 Q-51 32 -63 -34');
      oval(c,'#e1c6a3',-115,-17,16);
      oval(c,'#381d2a',-113,-17,9);
    });
    c.restore();
    path(c,'#967249','M-27 -124 H27 M-22 -112 H22',9);
  });
  path(c,skin,'M167 827 Q276 769 363 638 Q367 603 391 589 Q402 586 409 614 Q466 590 473 612 L482 642 Q477 687 418 699 Q335 885 253 929Z');
  path(c,skinShade,'M220 899 Q353 796 401 674 Q442 684 482 638 Q478 683 418 699 Q357 850 256 928Z');
  path(c,skinShade,'M413 631 L447 613 M428 645 L465 626 M441 658 L471 643',5);
  path(c,seam,'M16 933 Q-8 851 70 788 L210 721 Q297 778 340 903 L222 989 Q109 1014 16 933');
  path(c,indigo,'M11 916 Q0 832 68 782 L197 719 Q267 749 322 878 Q221 854 160 930 Q86 965 11 916');
  path(c,'#354b6d','M30 829 Q63 770 200 724 L230 748 Q121 748 30 829');
  path(c,'#3d5175','M187 737 Q252 794 302 907',7);
  placed(c,124,843,.59,()=>{
    oval(c,'#c0c7d4',0,-9,5);
    path(c,'#c0c7d4','M0 -5 L4 35',4);
    for (const s of [-1,1]) {
      oval(c,'#c0c7d4',17*s,-5,17,4,-.3*s);
      oval(c,'#c0c7d4',14*s,5,14,4,.3*s);
    }
  });
}

function props(c) {
  grid(c,16,8);
  const r = randomBrush(81);
  // Glazed pig. The wire disappears behind the two ceramic lugs.
  const clay = '#8d9290', shadow = '#525967';
  path(c,shadow,'M261 255 Q322 195 291 183 Q265 180 279 207 Q309 194 319 237',9);
  path(c,shadow,'M87 385 L79 461 Q99 477 126 460 L137 408 M221 399 L226 460 Q244 472 267 456 L271 370');
  path(c,clay,'M58 303 Q64 190 201 204 Q316 213 307 334 Q290 446 158 440 Q35 431 58 303');
  path(c,shadow,'M64 350 Q223 445 307 306 Q298 435 170 442 Q86 446 64 350');
  path(c,'#514b49','M105 222 Q89 85 184 85 Q257 90 247 227',6);
  oval(c,clay,112,217,15,23);
  oval(c,clay,244,224,17,24);
  path(c,clay,'M58 270 Q30 160 107 231 M177 231 Q270 145 235 283');
  path(c,shadow,'M68 254 Q55 191 93 233 M190 236 Q249 184 225 252');
  oval(c,'#798188',129,327,104,104);
  oval(c,'#afb1a4',115,353,89,73);
  oval(c,'#444250',114,353,77,62);
  oval(c,'#101524',110,361,69,53);
  oval(c,'#642c32',110,380,46,16);
  oval(c,'#151525',73,273,9,12);
  oval(c,'#151525',171,269,10,12);
  path(c,'#394e69','M208 306 Q249 289 252 323 T279 324 M210 381 Q249 347 253 384',7);

  const bottle = 'M366 83 L365 116 Q338 156 348 195 Q354 231 340 278 L336 435 Q335 466 357 469 H428 Q452 469 449 435 L445 282 Q430 235 438 194 Q447 154 418 118 L417 83Z';
  path(c,'#48888963',bottle);
  c.save();
  c.clip(new Path2D(bottle));
  rect(c,'#286669c9',336,280,117,191);
  oval(c,'#66ada5',392,281,54,8);
  path(c,'#a2d4cf80','M351 417 L357 283 L369 256 L366 428Z M360 186 Q357 161 381 136 L379 178Z');
  rect(c,'#17384391',410,158,23,295);
  c.restore();
  path(c,'#609a9c',bottle,8);
  oval(c,'#6ca6a3',391,220,22);
  oval(c,'#326569',397,225,15);
  oval(c,'#accecc',385,212,6);
  path(c,'#53868d','M345 181 Q388 196 440 181 M344 248 Q401 257 442 248 M345 443 Q388 454 444 443',10);
  rect(c,'#6099a1',354,71,75,31);
  oval(c,'#84b7b2',391,72,38,9);
  oval(c,'#204454',391,71,26,5);

  path(c,'#472c31','M460 429 L537 365 L726 381 L697 463 L477 458Z');
  path(c,'#968774','M472 423 L694 430 L722 380 L722 403 L695 453 L471 447Z');
  path(c,'#776054','M461 423 L533 360 L725 374 L693 434Z');
  path(c,'#ae9b81','M476 420 L540 367 L708 378 L676 426Z');
  path(c,'#664836','M536 369 L559 370 L504 421 L483 421Z');
  path(c,'#342b33','M610 397 L658 399 M594 405 L625 406',3);
  placed(c,535,468,-.29,()=>{
    rect(c,'#b57a36',0,-6,177,12);
    rect(c,'#85502f',0,2,175,5);
    path(c,'#b69d7e','M0 -6 L-27 0 L0 6Z');
    path(c,'#171a27','M-19 -2 L-28 0 L-19 2Z');
    rect(c,'#582c30',163,-7,15,14);
  });

  path(c,'#495363','M767 270 L649 83',6);
  path(c,'#83909b','M656 94 L607 18',4);
  path(c,'#171a24','M756 263 V207 Q756 184 779 184 H917 Q940 184 940 207 V265',18);
  path(c,'#59443e','M724 265 Q724 241 747 241 H965 Q991 241 991 266 V443 Q991 463 969 463 H747 Q724 463 724 441Z');
  rect(c,'#342c30',735,254,246,198);
  rect(c,'#c1a280',748,267,219,41);
  rect(c,'#47404a',757,278,201,19);
  for (let x=763; x<955; x+=r(10,17)) rect(c,'#af9274',x,279,3,r(4,13));
  rect(c,'#b24c39',878,273,4,28);
  oval(c,'#746151',824,381,66);
  oval(c,'#27232b',824,381,61);
  for (let y=-48; y<53; y+=14) {
    const w = Math.sqrt(54*54-y*y);
    path(c,'#51464a',`M${824-w} ${381+y} h${2*w}`,6);
  }
  for (const y of [347,412]) {
    oval(c,'#131726',934,y,27);
    oval(c,'#908275',931,y-3,23);
    oval(c,'#504646',931,y-3,17);
    path(c,'#bca689',`M931 ${y-3} l${y===347?9:-8} -15`,4);
  }
  for (const x of [34,56,202,264,312,467,504,649,712,743,887,979,1004])
    grass(c,r,x,495,r(30,89),'#070c13');
}

function duck(c) {
  grid(c,6,6);
  c.scale(2,2); // The waterline is at y=512 on this drawing.
  path(c,'#b58127','M135 512 Q37 429 62 305 Q105 331 165 324 Q213 282 307 324 Q250 280 267 199 C300 40 516 124 443 282 Q410 337 382 345 Q467 408 407 512Z');
  path(c,'#d8a43a','M87 336 Q146 362 204 343 Q252 317 325 356 Q382 398 344 458 Q180 502 87 336 M292 239 Q273 119 386 143 Q467 166 429 261 Q381 308 312 272Z');
  path(c,'#986029','M116 400 Q199 428 280 391 Q254 479 155 449Z');
  path(c,'#bb532d','M414 240 Q459 253 494 233 Q516 258 476 282 Q459 308 412 286Z');
  path(c,'#77362b','M427 272 Q464 275 488 263',6);
  oval(c,'#211c23',387,211,16,19);
  oval(c,'#ac9974',392,205,5);
}
