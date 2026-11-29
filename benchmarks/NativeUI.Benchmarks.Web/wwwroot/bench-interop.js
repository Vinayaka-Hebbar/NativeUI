// Instruments real browser DOM calls without mocking DOM behavior.
const counts = {
  createElement: 0,
  setAttribute: 0,
  removeAttribute: 0,
  setStyle: 0,
  removeStyle: 0,
  setClass: 0,
  setText: 0,
  appendOrInsert: 0,
  removeChild: 0,
};

let active = false;

const origCreateElement = document.createElement.bind(document);
document.createElement = (tagName, options) => {
  if (active) counts.createElement++;
  return origCreateElement(tagName, options);
};

const origSetAttribute = Element.prototype.setAttribute;
Element.prototype.setAttribute = function (name, value) {
  if (active) counts.setAttribute++;
  return origSetAttribute.call(this, name, value);
};

const origRemoveAttribute = Element.prototype.removeAttribute;
Element.prototype.removeAttribute = function (name) {
  if (active) counts.removeAttribute++;
  return origRemoveAttribute.call(this, name);
};

const origSetProperty = CSSStyleDeclaration.prototype.setProperty;
CSSStyleDeclaration.prototype.setProperty = function (prop, value, priority) {
  if (active) counts.setStyle++;
  return origSetProperty.call(this, prop, value, priority);
};

const origRemoveProperty = CSSStyleDeclaration.prototype.removeProperty;
CSSStyleDeclaration.prototype.removeProperty = function (prop) {
  if (active) counts.removeStyle++;
  return origRemoveProperty.call(this, prop);
};

const classDesc = Object.getOwnPropertyDescriptor(Element.prototype, "className");
if (classDesc?.set && classDesc.get) {
  Object.defineProperty(Element.prototype, "className", {
    configurable: true,
    enumerable: classDesc.enumerable,
    get: classDesc.get,
    set(val) {
      if (active) counts.setClass++;
      return classDesc.set.call(this, val);
    },
  });
}

const textDesc = Object.getOwnPropertyDescriptor(Node.prototype, "textContent");
if (textDesc?.set && textDesc.get) {
  Object.defineProperty(Node.prototype, "textContent", {
    configurable: true,
    enumerable: textDesc.enumerable,
    get: textDesc.get,
    set(val) {
      if (active) counts.setText++;
      return textDesc.set.call(this, val);
    },
  });
}

const origAppendChild = Node.prototype.appendChild;
Node.prototype.appendChild = function (child) {
  if (active) counts.appendOrInsert++;
  return origAppendChild.call(this, child);
};

const origInsertBefore = Node.prototype.insertBefore;
Node.prototype.insertBefore = function (newNode, refNode) {
  if (active) counts.appendOrInsert++;
  return origInsertBefore.call(this, newNode, refNode);
};

const origRemoveChild = Node.prototype.removeChild;
Node.prototype.removeChild = function (child) {
  if (active) counts.removeChild++;
  return origRemoveChild.call(this, child);
};

globalThis.__bench = {
  reset(enable) {
    for (const key of Object.keys(counts)) counts[key] = 0;
    active = !!enable;
  },
  stop() {
    active = false;
    const total =
      counts.createElement +
      counts.setAttribute +
      counts.removeAttribute +
      counts.setStyle +
      counts.removeStyle +
      counts.setClass +
      counts.setText +
      counts.appendOrInsert +
      counts.removeChild;
    return JSON.stringify({ ...counts, total });
  },
  setOutput(text) {
    const el = document.getElementById("results");
    if (el) el.textContent = text;
  },
  clearStage() {
    const stage = document.getElementById("bench-stage");
    if (stage) stage.textContent = "";
  },
};
