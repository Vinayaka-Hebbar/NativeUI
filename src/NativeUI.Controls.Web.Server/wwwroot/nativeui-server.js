(() => {
  const EDIT_CREATE = 1;
  const EDIT_CREATE_SVG = 2;
  const EDIT_APPEND = 3;
  const EDIT_INSERT = 4;
  const EDIT_REMOVE = 5;
  const EDIT_SET_ATTR = 6;
  const EDIT_REMOVE_ATTR = 7;
  const EDIT_SET_STYLE = 8;
  const EDIT_REMOVE_STYLE = 9;
  const EDIT_SET_TEXT = 10;
  const EDIT_FOCUS = 11;
  const EDIT_BLUR = 12;
  const EDIT_SCROLL_TO = 13;

  const root = document.querySelector("native-ui");
  if (!root) return;
  const nodes = new Map([[0, root]]);
  const ids = new WeakMap();
  const protocol = location.protocol === "https:" ? "wss:" : "ws:";
  const ws = new WebSocket(`${protocol}//${location.host}/_nativeui/ws${location.search}`);
  let initialized = false;

  ws.addEventListener("message", (event) => {
    if (!initialized) {
      root.replaceChildren();
      initialized = true;
    }

    const batch = JSON.parse(event.data);
    for (const op of batch) {
      const kind = op[0];
      if (kind === EDIT_CREATE) {
        const el = op[2] === "svg"
          ? document.createElementNS("http://www.w3.org/2000/svg", "svg")
          : document.createElement(op[2]);
        nodes.set(op[1], el);
        ids.set(el, op[1]);
      } else if (kind === EDIT_CREATE_SVG) {
        const el = op[2] === "#text"
          ? document.createTextNode(op[3] ?? "")
          : document.createElementNS("http://www.w3.org/2000/svg", op[2]);
        if (op[2] !== "#text" && op[3]) el.textContent = op[3];
        nodes.set(op[1], el);
      } else if (kind === EDIT_APPEND) {
        const parent = nodes.get(op[1]);
        const child = nodes.get(op[2]);
        if (parent && child) parent.appendChild(child);
      } else if (kind === EDIT_INSERT) {
        const parent = nodes.get(op[1]);
        const child = nodes.get(op[2]);
        if (parent && child) parent.insertBefore(child, parent.children[op[3]] || null);
      } else if (kind === EDIT_REMOVE) {
        const el = nodes.get(op[1]);
        if (el) {
          el.remove();
          nodes.delete(op[1]);
        }
      } else if (kind === EDIT_SET_ATTR) {
        const el = nodes.get(op[1]);
        if (!el) continue;
        if (op[2] === "value" && "value" in el) el.value = op[3] ?? "";
        else el.setAttribute(op[2], op[3] ?? "");
      } else if (kind === EDIT_REMOVE_ATTR) {
        nodes.get(op[1])?.removeAttribute(op[2]);
      } else if (kind === EDIT_SET_STYLE) {
        nodes.get(op[1])?.style.setProperty(op[2], op[3] ?? "");
      } else if (kind === EDIT_REMOVE_STYLE) {
        nodes.get(op[1])?.style.removeProperty(op[2]);
      } else if (kind === EDIT_SET_TEXT) {
        const el = nodes.get(op[1]);
        if (el) el.textContent = op[2];
      } else if (kind === EDIT_FOCUS) {
        nodes.get(op[1])?.focus();
      } else if (kind === EDIT_BLUR) {
        nodes.get(op[1])?.blur();
      } else if (kind === EDIT_SCROLL_TO) {
        nodes.get(op[1])?.scrollTo(op[2], op[3]);
      }
    }
  });

  const findId = (target) => {
    let cur = target;
    while (cur && cur !== root) {
      const id = ids.get(cur);
      if (id !== undefined) return id;
      cur = cur.parentElement;
    }
    return 0;
  };

  const sendPointer = (type, e) => {
    const id = findId(e.target);
    if (id && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify({ type, nodeId: id, x: e.clientX, y: e.clientY }));
    }
  };

  root.addEventListener("pointerdown", (e) => sendPointer("down", e));
  root.addEventListener("pointerup", (e) => sendPointer("up", e));

  root.addEventListener("input", (e) => {
    const id = findId(e.target);
    if (id && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify({ type: "input", nodeId: id, value: e.target.value ?? "" }));
    }
  });

  const pendingScrolls = new Set();
  root.addEventListener("scroll", (e) => {
    const el = e.target;
    const id = ids.get(el);
    if (!id || pendingScrolls.has(id)) return;
    pendingScrolls.add(id);
    requestAnimationFrame(() => {
      pendingScrolls.delete(id);
      if (ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify({
          type: "scroll",
          nodeId: id,
          scrollLeft: el.scrollLeft,
          scrollTop: el.scrollTop,
          scrollWidth: el.scrollWidth,
          scrollHeight: el.scrollHeight,
          clientWidth: el.clientWidth,
          clientHeight: el.clientHeight
        }));
      }
    });
  }, { capture: true, passive: true });
})();
