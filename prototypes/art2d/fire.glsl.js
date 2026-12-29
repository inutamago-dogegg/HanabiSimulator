export const steps = 40

export const screen = `
out vec2 uv;
void main() {
  uv = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
  gl_Position = vec4(uv * 2.0 - 1.0, 0.0, 1.0);
}`

export const shrink = `
uniform sampler2D source;
uniform vec2 sourceSize;
in vec2 uv;
out vec4 color;
void main() {
  vec2 d = vec2(0.75) / sourceSize;
  color = (texture(source, uv + d) + texture(source, uv - d)
         + texture(source, uv + vec2(d.x, -d.y))
         + texture(source, uv + vec2(-d.x, d.y))) * 0.25;
}`

export const burstVertex = `
uniform int mode; // ribbon, star, falling cinder
out vec2 local;
out vec3 energy;

float rand(float n) {
  uint x = uint(n) * 747796405u + 2891336453u;
  x = ((x >> ((x >> 28u) + 4u)) ^ x) * 277803737u;
  return float((x >> 22u) ^ x) / 4294967296.0;
}

#if ULTRA
const float drag = 1.08;
const float speed = 1.04;
const float origin = 0.79;
const float endTime = 4.7;
#else
const float drag = 1.55;
const float speed = 0.39;
const float origin = 0.687;
const float endTime = 2.15;
#endif
const vec2 terminal = vec2(0.0, -0.135);
vec2 positionAt(vec2 v, float t) {
  return vec2(0.0, origin) + terminal * t
       + (v - terminal) * ((1.0 - exp(-drag * t)) / drag);
}

void main() {
  bool trail = mode == 0;
  bool spark = mode == 2;
  float id = float(spark ? gl_InstanceID / 2 : gl_InstanceID);
  float seed = rand(id + 3000.0);
  float angle = rand(id) * 6.2831853;
  float z = rand(id + 2000.0) * 2.0 - 1.0;
  float radius = sqrt(max(0.0, 1.0 - z*z));
  vec2 direction = vec2(cos(angle), sin(angle));
  vec2 v = direction * speed * radius * (0.956 + 0.044 * seed);
  if (seed < 0.14) v *= 0.4 + 2.2 * seed;
  float life = endTime * (0.82 + 0.36 * rand(id + 4000.0));
  float span = (ULTRA == 1 ? 2.8 : 1.06) * (0.6 + 0.6 * seed);
  float u = float(gl_VertexID / 2) / float(STEPS);
  float grain = rand(float(gl_InstanceID) + 5000.0);
  float age = trail ? u * min(time, span) : (spark ? fract(time * 1.7 + grain) * 0.58 : 0.0);
  float t = max(0.0, time - age);
  vec2 p = positionAt(v, t);
  float fade = (1.0 - smoothstep(0.69 * life, life, t))
             * smoothstep(0.0, 0.07, t) * smoothstep(0.0, 0.32, length(v) / speed + 0.04);
  float edge = 0.35 + 0.65 * pow(radius, 6.0);
  float strength = edge * fade * (0.55 + seed) * (ULTRA == 1 ? 0.61 : 1.0);
  vec3 gold = vec3(1.0, 0.48, 0.105);
  vec3 tip = gold;
#if !ULTRA
  tip = mix(gold, vec3(1.0, 0.014, 0.044), smoothstep(0.83, 1.32, t + 0.14 * seed));
#endif
  float side = float(gl_VertexID & 1) * 2.0 - 1.0;
  if (trail) {
    vec2 tangent = terminal + (v - terminal) * exp(-drag * t);
    vec2 normal = vec2(-tangent.y, tangent.x) / max(0.00001, length(tangent));
    float thickness = max(0.65, size.y * 0.00086);
    float heat = 1.0 - age / span;
    float power = 1.05;
#ifdef ILLUST
    thickness = size.y * (0.0006 + 0.00145 * pow(sin(3.14159 * u), 2.0));
    power = 0.76;
#elif defined(PIXEL)
    thickness = 0.49;
    power = 0.84;
#endif
    p += normal * side * thickness / size.y;
    local = vec2(side, heat);
    vec3 tail = mix(vec3(1.0, 0.09, 0.009), gold, heat * heat);
    energy = mix(tail, tip, smoothstep(0.88, 1.0, heat)) * power * strength * heat * heat;
  } else {
    local = vec2(side, float(gl_VertexID / 2) * 2.0 - 1.0);
    float halfWidth = max(1.5, size.y * 0.0022);
    energy = tip * (4.8 * strength);
    if (spark) {
      p += vec2((grain - 0.5) * 0.019, -0.07 * age) * age;
      halfWidth *= 0.56;
      energy = vec3(1.0, 0.27, 0.025) * strength * (1.0 - age / 0.58);
    }
#ifdef ILLUST
    halfWidth *= 1.35;
#elif defined(PIXEL)
    halfWidth = spark || seed < 0.76 ? 0.5 : 1.0;
    p = (floor(p * size.y + 0.5 * size * vec2(1.0, 0.0)) + vec2(fract(halfWidth))
        - 0.5 * size * vec2(1.0, 0.0)) / size.y;
#endif
    p += local * halfWidth / size.y;
  }
  gl_Position = vec4(p * vec2(size.y / size.x, 1.0) * 2.0 - vec2(0.0, 1.0), 0.0, 1.0);
}`

export const burstFragment = `
uniform int mode;
in vec2 local;
in vec3 energy;
out vec4 color;
void main() {
  float d = mode == 0 ? abs(local.x) : length(local);
#ifdef PIXEL
  if (mode == 0 && fract(dot(floor(gl_FragCoord.xy), vec2(0.75488, 0.56984))) > local.y * 0.66) discard;
  float weight = 1.0;
#elif defined(ILLUST)
  float weight = 1.0 - smoothstep(0.73, 1.0, d);
#else
  float weight = exp(-3.2 * d*d);
#endif
  color = vec4(energy * weight, 0.0);
}`
