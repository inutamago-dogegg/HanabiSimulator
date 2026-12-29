import { screen, shrink, burstVertex, burstFragment, steps } from './fire.glsl.js'
import { landscape } from './landscape.glsl.js'

const params = new URLSearchParams(location.search)
const width = Math.max(1, Math.floor(Number(params.get('w')) || 1600))
const height = Math.max(1, Math.floor(Number(params.get('h')) || 900))
const fixed = params.has('t')
const shot = params.get('shot') || 'kiku'
const count = shot === 'wait' ? 0 : shot === 'ultra' ? 1600 : 300
const styles = { real: '写実', illust: '版画', pixel: 'ドット絵' }
const main = document.querySelector('main')

function linkTo(key, value, name) {
  const link = document.createElement('a')
  const query = new URLSearchParams(params)
  query.set(key, value)
  link.href = '?' + query
  link.textContent = name
  return link
}

function makeView(style) {
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  canvas.setAttribute('aria-label', styles[style])
  if (main.classList.contains('compare')) {
    const link = linkTo('style', style, styles[style])
    link.append(canvas)
    main.append(link)
  } else {
    main.append(canvas)
  }
  const gl = canvas.getContext('webgl2', { alpha: false, antialias: false, preserveDrawingBuffer: true })
  if (!gl?.getExtension('EXT_color_buffer_float')) {
    throw new Error('WebGL2 と浮動小数の描画バッファが必要です')
  }
  const scale = style === 'pixel' ? Math.max(1, Math.round(height / 270)) : 1
  const w = Math.ceil(width / scale)
  const h = Math.ceil(height / scale)
  const header = `#version 300 es
#define ${style.toUpperCase()} 1
#define ULTRA ${count === 1600 ? 1 : 0}
#define STEPS ${steps}
precision highp float;
precision highp int;
uniform vec2 size;
uniform float time;
`

  function program(vertex, fragment) {
    const p = gl.createProgram()
    for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
      const shader = gl.createShader(type)
      gl.shaderSource(shader, header + source)
      gl.compileShader(shader)
      if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader))
      gl.attachShader(p, shader)
      gl.deleteShader(shader)
    }
    gl.linkProgram(p)
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p))
    gl.useProgram(p)
    gl.uniform2f(gl.getUniformLocation(p, 'size'), w, h)
    return p
  }

  function surface(x, y, unit, format) {
    const texture = gl.createTexture()
    gl.activeTexture(gl.TEXTURE0 + unit)
    gl.bindTexture(gl.TEXTURE_2D, texture)
    gl.texStorage2D(gl.TEXTURE_2D, 1, format, x, y)
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR)
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR)
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE)
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE)
    const buffer = gl.createFramebuffer()
    gl.bindFramebuffer(gl.FRAMEBUFFER, buffer)
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, texture, 0)
    if (gl.checkFramebufferStatus(gl.FRAMEBUFFER) !== gl.FRAMEBUFFER_COMPLETE) {
      throw new Error('描画バッファを作成できません')
    }
    return { x, y, buffer, texture }
  }

  const fire = program(burstVertex, burstFragment)
  const mode = gl.getUniformLocation(fire, 'mode')
  const fireTime = gl.getUniformLocation(fire, 'time')
  const down = program(screen, shrink)
  const sourceSize = gl.getUniformLocation(down, 'sourceSize')
  const scene = program(screen, landscape)
  const sceneTime = gl.getUniformLocation(scene, 'time')
  gl.uniform1i(gl.getUniformLocation(scene, 'activeShot'), Number(count > 0))
  const chain = []
  for (let i = 0; i < 6; i++) {
    chain.push(surface(Math.max(1, w >> i), Math.max(1, h >> i), i, gl.RGBA16F))
    gl.uniform1i(gl.getUniformLocation(scene, 'layer' + i), i)
  }
  const output = scale > 1 ? surface(w, h, 6, gl.RGBA8) : { buffer: null, x: w, y: h }
  gl.activeTexture(gl.TEXTURE0)
  gl.blendFunc(gl.ONE, gl.ONE)

  function target({ buffer, x, y }) {
    gl.bindFramebuffer(gl.FRAMEBUFFER, buffer)
    gl.viewport(0, 0, x, y)
  }

  return seconds => {
    target(chain[0])
    gl.clear(gl.COLOR_BUFFER_BIT)
    if (count) {
      gl.enable(gl.BLEND)
      gl.useProgram(fire)
      gl.uniform1f(fireTime, seconds)
      gl.uniform1i(mode, 0)
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 2 * (steps + 1), count)
      gl.uniform1i(mode, 1)
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, count)
      gl.uniform1i(mode, 2)
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, count * 2)
      gl.disable(gl.BLEND)
    }
    gl.useProgram(down)
    for (let i = 1; i < chain.length; i++) {
      const prev = chain[i - 1]
      target(chain[i])
      gl.bindTexture(gl.TEXTURE_2D, prev.texture)
      gl.uniform2f(sourceSize, prev.x, prev.y)
      gl.drawArrays(gl.TRIANGLES, 0, 3)
    }
    gl.bindTexture(gl.TEXTURE_2D, chain[0].texture)
    target(output)
    gl.useProgram(scene)
    gl.uniform1f(sceneTime, seconds)
    gl.drawArrays(gl.TRIANGLES, 0, 3)
    if (scale > 1) {
      gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, null)
      gl.blitFramebuffer(0, 0, w, h, 0, 0, w * scale, h * scale, gl.COLOR_BUFFER_BIT, gl.NEAREST)
    }
    const error = gl.getError()
    if (error) throw new Error(style + ' WebGL ' + error)
    if (fixed) gl.finish()
  }
}

function start() {
  const style = params.get('style')
  const views = []
  if (Object.hasOwn(styles, style)) {
    views.push(makeView(style))
  } else {
    main.className = 'compare'
    const nav = document.createElement('nav')
    for (const [id, name] of [['wait', '待機'], ['kiku', '菊'], ['ultra', '超大玉']]) {
      const link = linkTo('shot', id, name)
      if (id === shot) link.setAttribute('aria-current', 'page')
      nav.append(link)
    }
    main.append(nav)
    for (const id of Object.keys(styles)) views.push(makeView(id))
  }
  if (fixed) {
    for (const draw of views) draw(Math.max(0, Number(params.get('t')) || 0))
    document.title = 'ready'
    return
  }
  const output = document.querySelector('output')
  const startTime = performance.now()
  let sample = startTime
  let frames = 0
  function frame(now) {
    const elapsed = Math.max(0, now - startTime) / 1000
    for (const draw of views) draw(elapsed % (count === 1600 ? 7 : 4.5))
    frames++
    if (now - sample >= 500) {
      output.textContent = ((now - sample) / frames).toFixed(1) + ' ms'
      frames = 0
      sample = now
    }
    requestAnimationFrame(frame)
  }
  requestAnimationFrame(frame)
}

try {
  start()
} catch (error) {
  const message = document.createElement('pre')
  message.textContent = error.message
  main.replaceChildren(message)
  throw error
}
