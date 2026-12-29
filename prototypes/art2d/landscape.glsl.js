export const landscape = `
in vec2 uv;
out vec4 color;
uniform bool activeShot;
uniform sampler2D layer0, layer1, layer2, layer3, layer4, layer5;

#if ULTRA
const float origin = 0.79;
const float radius = 0.75;
#else
const float origin = 0.687;
const float radius = 0.225;
#endif
#ifdef REAL
const vec3 zenith = vec3(0.009, 0.024, 0.065);
const vec3 horizon = vec3(0.103, 0.205, 0.294);
const vec3 ridge = vec3(0.034, 0.082, 0.125);
const vec3 ink = vec3(0.008, 0.019, 0.034);
#elif defined(ILLUST)
const vec3 zenith = vec3(0.038, 0.071, 0.186);
const vec3 horizon = vec3(0.115, 0.339, 0.54);
const vec3 ridge = vec3(0.04, 0.142, 0.267);
const vec3 ink = vec3(0.011, 0.026, 0.081);
#else
const vec3 zenith = vec3(0.039, 0.047, 0.16);
const vec3 horizon = vec3(0.147, 0.32, 0.59);
const vec3 ridge = vec3(0.087, 0.134, 0.30);
const vec3 ink = vec3(0.018, 0.022, 0.065);
#endif

float hash(vec2 p) {
  vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
  q += dot(q, q.yzx + 33.33);
  return fract((q.x + q.y) * q.z);
}
float noise(vec2 p) {
  vec2 i = floor(p);
  vec2 f = fract(p);
  f = f*f*(3.0-2.0*f);
  return mix(mix(hash(i), hash(i+vec2(1,0)), f.x),
             mix(hash(i+vec2(0,1)), hash(i+1.0), f.x), f.y);
}
float mist(vec2 p) {
  return noise(p)*0.54 + noise(p*2.11)*0.27 + noise(p*4.3)*0.13 + noise(p*9.3)*0.06;
}
float segment(vec2 q, vec2 a, vec2 b) {
  vec2 v = b-a;
  return length(q-a-v*clamp(dot(q-a,v)/dot(v,v),0.0,1.0));
}
float oval(vec2 q, vec2 center, vec2 r) {
  return (length((q-center)/r)-1.0)*min(r.x,r.y);
}
float mask(float distanceToEdge) {
#ifdef PIXEL
  return step(distanceToEdge, 0.0);
#else
  return 1.0-smoothstep(-0.62/size.y, 0.62/size.y, distanceToEdge);
#endif
}

vec3 glow(vec2 st) {
  vec3 fine = texture(layer1,st).rgb + texture(layer2,st).rgb;
  vec3 wide = texture(layer3,st).rgb + texture(layer4,st).rgb + texture(layer5,st).rgb;
#ifdef REAL
  return 0.40 * fine + 0.39 * wide;
#elif defined(ILLUST)
  return 0.053 * fine + 0.036 * wide;
#else
  return floor(fine*5.0)*0.041 + floor(wide*12.0)*0.014;
#endif
}

vec3 sky(vec2 p, vec3 light, float flash) {
  float y = clamp((p.y-0.34)/0.66,0.0,1.0);
  float air = pow(1.0-y, 2.1);
  vec2 drift = vec2(time * 0.007,0);
  float cloud = mist((p-drift)*vec2(3.6,19.0)+17.0);
  float dist = length(p-vec2(0,origin));
  float influence = exp(-dist*dist / (radius*radius*1.35));
  float smoke = mist((p-drift*3.0)*12.0+5.0);
  float plume = influence*smoothstep(0.34,0.73,smoke)*smoothstep(0.04,1.1,time);
  vec3 c;
#ifdef REAL
  c = mix(zenith,horizon,air);
  c += vec3(0.024,0.049,0.077)*smoothstep(0.52,0.78,cloud);
  c += light*(plume*0.21 + (0.02 + 0.24*smoothstep(0.48,0.84,cloud))*influence);
  if (activeShot) c += vec3(0.024,0.034,0.049)*plume;
#else
  c = mix(zenith,horizon, floor(air*5.0)*0.2);
  float cloudFace = step(0.645,cloud) + step(0.735,cloud)*0.5;
  c += vec3(0.032,0.055,0.092)*cloudFace;
  c += light*(0.16*cloudFace*step(0.22,influence) + 0.09*step(0.45,plume));
#endif
  vec2 field = p * 24.0;
  vec2 cell = floor(field);
  float magnitude = hash(cell+47.0);
  vec2 star = fract(field)-0.14-0.72*vec2(hash(cell),hash(cell-91.0));
  float d = length(star)/24.0;
  if (magnitude > 0.76) {
    float twinkle = 0.85 + 0.15*sin(time*1.7+magnitude*313.0);
    c += vec3(0.73,0.84,1.0)*twinkle*(1.0-flash*0.64)
       * mask(d - (0.00032+0.00075*pow(magnitude,20.0)));
  }
  float farHill = 0.39 + 0.085*noise(vec2(p.x*3.5,8)) + 0.033*noise(vec2(p.x*11.0,10))
                + 0.009*noise(vec2(p.x*84.0,7));
  float nearHill = 0.36 + 0.050*noise(vec2(p.x*6.0,2)) + 0.009*noise(vec2(p.x*105.0,1));
  c = mix(c,ridge*1.38+light*0.036,mask(p.y-farHill));
  c = mix(c,ridge*0.72,mask(p.y-nearHill));
  return c;
}

// A truss crossing the river bend. The right end continues off screen.
float bridge(vec2 p) {
  vec2 q = p - vec2(min(0.115,0.19*size.x/size.y),0.358);
  float bay = mod(q.x,0.082);
  float zigzag = abs(bay-0.041);
  float truss = min(abs(q.y-0.038)-0.0015,abs(q.y-zigzag*0.93)-0.00145);
  float deck = abs(q.y)-0.0035;
  float pier = max(min(bay,0.082-bay)-0.005, q.y);
  return max(-q.x, min(min(deck, pier),max(truss,max(-q.y,q.y-0.039))));
}

vec3 shore(vec2 p, vec3 c) {
  float x = p.x;
  float y = p.y - 0.34;
  float lot = floor(x/0.041);
  float home = hash(vec2(lot,9));
  float dx = abs(mod(x,0.041)-0.0205);
  float roof = 0.011+0.016*home-0.42*dx;
  float house = max(dx-0.018, y-roof);
  float trees = 0.006+0.016*noise(vec2(x*90.0,0))+0.005*noise(vec2(x*310.0,4));
  c = mix(c,ink*1.3,mask(y-trees));
  c = mix(c,ink,mask(house));
  float poleX = mod(x+0.08,0.177)-0.0885;
  float pole = max(abs(poleX)-0.00125,y-0.055);
  float crossbar = max(abs(poleX)-0.009,abs(y-0.049)-0.001);
  float wire = abs(y-0.038-1.4*poleX*poleX)-0.00048;
  c = mix(c,ink,mask(min(min(pole,crossbar),wire)));
  c = mix(c,ink*0.72,mask(bridge(p)));
  return c;
}

vec3 lamps(vec2 p, bool water) {
  float block = floor(p.x*29.0);
  float seed = hash(vec2(block,18));
  float x = (block+0.21+seed*0.54)/29.0;
  float dx = abs(p.x-x);
  float dy = p.y - (0.344+seed*0.006);
  vec3 tint = seed > 0.83 ? vec3(0.52,0.95,1.0) : vec3(1.0,0.63,0.24);
  if (seed < 0.57) return vec3(0);
  if (water) return tint*0.57*exp(-dx*340.0+dy*14.0);
  float d = length(vec2(dx*0.83,dy));
  return tint*(mask(d-0.00125)+0.29*exp(-d*208.0));
}

vec3 river(vec2 p, vec3 light) {
  float depth = (0.34-p.y)/0.12;
  vec2 wave = p*vec2(40.0,460.0);
  float chop = noise(wave+vec2(0.0,time*1.3));
  float small = hash(floor(p*vec2(133.0,570.0)));
  float ripple = 0.77*chop+0.23*small;
  float x = p.x+(ripple-0.5)*(0.04+0.19*depth);
  float stripe = smoothstep(0.35,0.82,ripple);
#ifdef REAL
  vec3 c = mix(ridge*1.12,zenith*0.48,depth)+vec3(0.028,0.072,0.096)*stripe;
#else
  stripe = floor(stripe*3.0)/3.0;
  vec3 c = mix(ridge,zenith,step(0.57,depth))+vec3(0.041,0.101,0.14)*stripe;
#endif
  c += lamps(vec2(x,p.y),true)*stripe;
  if (activeShot) {
    // Sample different heights of the burst along each broken vertical reflection.
    float sx = 0.5+x*size.y/size.x;
    vec3 reflected = vec3(0);
    for (int i=0; i<5; i++) {
      float sy = 0.385+0.113*float(i)+0.118*fract(depth*4.0+small);
      reflected += texture(layer4,vec2(sx,sy)).rgb;
    }
    c += (1.0-exp(-reflected*3.2))*(0.07+0.80*stripe);
    c += light*exp(-abs(x)*6.0)*(0.06+0.46*stripe);
  }
  return c;
}

// One cell per blade, with the root shifted by the lean at the current height.
float grass(vec2 p, float density, float base, float lengthScale) {
  float x = p.x*density;
  float y = p.y-base;
  float clump = noise(vec2(p.x*16.0,base*101.0));
  float blade = x-y*density*(clump-0.5)*1.9;
  float seed = hash(vec2(floor(blade),base));
  float h = lengthScale*(0.14+0.86*seed)*(0.24+clump);
  float width = (0.07+0.18*seed)*(1.0-clamp(y/h,0.0,1.0));
  return mask(max(y-h,(abs(fract(blade)-0.5)-width)/density));
}

// Local units are thousandths of the frame height.
float figure(vec2 q) {
  float bun = length(q-vec2(-5,84))-6.3;
  float head = oval(q,vec2(0,71),vec2(11.1,13.1));
  float neck = segment(q,vec2(0,56),vec2(0,64))-5.7;
  float back = segment(q,vec2(-2,15),vec2(0,45))-mix(16.0,12.2,smoothstep(15.0,45.0,q.y));
  float sleeve = segment(q,vec2(-12,47),vec2(-21,19))-6.8;
  float lap = segment(q,vec2(-11,7),vec2(22,13))-8.8;
  float knee = oval(q,vec2(22,17),vec2(11,14));
  float elbow = segment(q,vec2(10,46),vec2(21,28))-7.5;
  float arm = segment(q,vec2(21,27),vec2(34,38))-3.4;
  float hand = length(q-vec2(35,39))-4.0;
  return min(min(bun,min(head,neck)),min(min(back,sleeve),min(min(lap,knee),min(elbow,min(arm,hand)))));
}
vec3 spectator(vec2 q, vec3 c, vec3 light) {
  float d = figure(q);
  vec3 cloth = ink*0.63;
  if (q.y < 57.0 && q.x < 27.0) {
    cloth = ridge*0.56;
    float folds = abs(q.x+3.0+0.21*q.y);
    cloth += ridge*0.39*mask(abs(folds-10.0)/1000.0-0.0007);
    if (abs(q.y-28.0-0.07*q.x)<5.0) cloth = vec3(0.135,0.038,0.048);
    if (abs(q.y-56.0+0.32*abs(q.x))<1.2) cloth = vec3(0.21,0.26,0.33);
  }
  float rim = mask((figure(q+vec2(1.5,2.0))-1.0)/1000.0);
  cloth += (1.0-rim)*(vec3(0.068,0.115,0.16)+light*0.85);
  c = mix(c,cloth,mask(d/1000.0));
  vec2 fan = mat2(0.91,0.414,-0.414,0.91)*(q-vec2(35,39));
  float handle = segment(fan,vec2(0,1.2),vec2(0,16))-1.0;
  float leaf = oval(fan,vec2(0,24),vec2(14.5,15.3));
  float ribs = abs(sin(atan(fan.x,fan.y+0.01)*22.0));
  vec3 paper = vec3(0.24,0.37,0.44) + light*0.55;
  if (leaf > -1.6 || ribs < 0.125) paper *= 0.55;
  if (length(fan-vec2(3,26)) < 4.8) paper = vec3(0.57,0.125,0.074)+light*0.35;
  c = mix(c,ink+0.1,mask(handle/1000.0));
  c = mix(c,paper,mask(leaf/1000.0));

  vec2 b = q-vec2(-43,0);
  float bottleWidth = 4.0-2.3*smoothstep(10.0,15.0,b.y)
                    + 1.32*exp(-0.19*(b.y-18.0)*(b.y-18.0))+step(23.0,b.y);
  float bottle = max(abs(b.x)-bottleWidth,abs(b.y-13.0)-13.0);
  vec3 glass = vec3(0.018,0.155,0.194);
  if (abs(b.y-6.8)<3.1) glass = vec3(0.078,0.34,0.45);
  if (abs(b.x-1.7)<0.67 || b.y>23.0 || length(b-vec2(0,17))<1.2)
    glass += vec3(0.21,0.42,0.42)+light;
  return mix(c,glass,mask(bottle/1000.0));
}

vec3 bank(vec2 p, vec3 light) {
  vec2 q = (p-vec2(-min(0.34,0.235*size.x/size.y),0.154))*1000.0;
  float base = 0.219+0.004*sin(p.x*28.0)+0.003*noise(vec2(53.0*p.x,6));
  float path = smoothstep(0.053,0.119,abs(q.x)*0.001);
  base -= (1.0-path)*0.068;
  float blades = grass(p,246.0,base,0.035);
  float ground = max(mask(p.y-base),blades);
  vec3 c = mix(ink*0.74,vec3(0.018,0.085,0.093)+light*0.079,blades*smoothstep(base-0.012,base+0.012,p.y)*0.7);
  c += ridge*0.19*noise(p*vec2(53.0,240.0));
  if (p.y<0.16) {
    float tufts = grass(p,181.0,0.125+0.021*sin(p.x*27.0),0.032);
    c = mix(c,ink*0.52+vec3(0.002,0.021,0.013),tufts*smoothstep(0.105,0.14,p.y));
  }
  if (abs(q.x)<70.0 && q.y > -8.0 && q.y < 97.0) c = spectator(q,c,light);
  return mix(c,ink*0.4,smoothstep(0.15,0.02,p.y));
}

#ifdef PIXEL
vec3 palette(vec3 c, float checker) {
  const vec3 colors[16] = vec3[16](
    vec3(3,4,14), vec3(8,13,34), vec3(14,25,57), vec3(27,40,84),
    vec3(36,64,119), vec3(47,91,149), vec3(82,142,181), vec3(158,216,224),
    vec3(8,32,41), vec3(19,70,79), vec3(96,38,54), vec3(182,45,58),
    vec3(248,71,64), vec3(250,145,57), vec3(255,210,103), vec3(255,246,205));
  vec3 value = c*255.0;
  vec3 best = colors[0];
  float error = 1e6;
  for (int i=0; i<16; i++) {
    vec3 delta = value-colors[i];
    float e = dot(delta,delta);
    if (e<error) {
      error=e;
      best=colors[i];
    }
  }
  vec3 result = best;
  float second = 1e6;
  for (int i=0; i<16; i++) {
    vec3 delta = colors[i]-best;
    float fraction = dot(value-best,delta)/max(1.0,dot(delta,delta));
    float e = dot(value-colors[i],value-colors[i]);
    if (fraction>0.29 && e<second && checker>0.5) {
      second=e;
      result=colors[i];
    }
  }
  return result/255.0;
}
#endif

void main() {
  vec2 p = vec2((uv.x-0.5)*size.x/size.y,uv.y);
  float flash = activeShot ? exp(-time*5.1) : 0.0;
  float burn = activeShot ? 1.0-smoothstep(ULTRA == 1 ? 2.5 : 1.1, ULTRA == 1 ? 5.6 : 2.8,time) : 0.0;
  vec3 light = vec3(1.0,0.605,0.24);
#if !ULTRA
  light = mix(light,vec3(1.0,0.12,0.057),0.72*smoothstep(0.94,1.43,time));
#endif
  light *= 0.70*flash + 0.55*burn*smoothstep(0.0,0.65,time);
  vec3 c;
  if (p.y < 0.34) {
    c = river(p,light);
  } else {
    c = sky(p,light,flash);
    if (activeShot) {
      vec3 hdr = texture(layer0,uv).rgb + glow(uv);
      vec2 delta = p-vec2(0,origin);
      hdr += flash*vec3(5.0,2.6,1.1)*exp(-length(delta)*128.0);
      // Compress the very dense common origin without dulling the rim.
      hdr *= mix(0.22,1.0,smoothstep(0.0,radius*0.33,length(delta)));
      c = sqrt(1.0-(1.0-c*c)*exp(-hdr));
    }
    if (p.y<0.41) c = shore(p,c);
  }
  if (p.y<0.38) c += lamps(p,false);
  if (p.y<0.28) c = bank(p,light);
  vec2 pixel = floor(gl_FragCoord.xy);
#ifdef PIXEL
  c = palette(c,mod(pixel.x+pixel.y,2.0));
#else
  float grain = hash(pixel)-hash(pixel+277.0);
#ifdef ILLUST
  c += (grain*0.047 + (noise(pixel*0.36)-0.5)*0.036)*smoothstep(0.0,0.13,c.b);
#else
  c += grain/255.0;
#endif
#endif
  color = vec4(c,1.0);
}`
