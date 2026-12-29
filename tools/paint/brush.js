'use strict';

function randomBrush(seed) {
  return (min = 0, max = 1) => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return min + (max - min) * seed / 4294967296;
  };
}

function path(c, color, d, width = 0) {
  const shape = new Path2D(d);
  if (width) {
    c.strokeStyle = color;
    c.lineWidth = width;
    c.stroke(shape);
  } else {
    c.fillStyle = color;
    c.fill(shape);
  }
}

function oval(c, color, x, y, rx, ry = rx, angle = 0) {
  c.fillStyle = color;
  c.beginPath();
  c.ellipse(x, y, rx, ry, angle, 0, Math.PI * 2);
  c.fill();
}

function rect(c, color, x, y, w, h) {
  c.fillStyle = color;
  c.fillRect(x, y, w, h);
}

function fade(c, bottom, top, stops) {
  const gradient = c.createLinearGradient(0, bottom, 0, top);
  for (const [at, color] of stops) gradient.addColorStop(at, color);
  return gradient;
}

function placed(c, x, y, angle, draw) {
  c.save();
  c.translate(x, y);
  c.rotate(angle);
  draw();
  c.restore();
}

// Two sides meet at a fine tip, with the bend independent of the lean.
function leaf(c, color, x, y, dx, dy, width, bend) {
  const mx = x + dx * .44 + bend;
  const my = y + dy * .78;
  path(c, color, `M${x-width/2} ${y} Q${mx-width/2} ${my} ${x+dx} ${y+dy}
    Q${mx+width*.33} ${my} ${x+width/2} ${y}Z`);
}
