(() => {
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
      if (kind === "create") {
        const el = op[2] === "svg"
          ? document.createElementNS("http://www.w3.org/2000/svg", "svg")
          : document.createElement(op[2]);
        nodes.set(op[1], el);
        ids.set(el, op[1]);
      } else if (kind === "createSvg") {
        const el = op[2] === "#text"
          ? document.createTextNode(op[3] ?? "")
          : document.createElementNS("http://www.w3.org/2000/svg", op[2]);
        if (op[2] !== "#text" && op[3]) el.textContent = op[3];
        nodes.set(op[1], el);
      } else if (kind === "append") {
        const parent = nodes.get(op[1]);
        const child = nodes.get(op[2]);
        if (parent && child) parent.appendChild(child);
      } else if (kind === "insert") {
        const parent = nodes.get(op[1]);
        const child = nodes.get(op[2]);
        if (parent && child) parent.insertBefore(child, parent.children[op[3]] || null);
      } else if (kind === "remove") {
        const el = nodes.get(op[1]);
        if (el) {
          el.remove();
          nodes.delete(op[1]);
        }
      } else if (kind === "attr") {
        const el = nodes.get(op[1]);
        if (!el) continue;
        if (op[3] === null) el.removeAttribute(op[2]);
        else if (op[2] === "value" && "value" in el) el.value = op[3];
        else el.setAttribute(op[2], op[3]);
      } else if (kind === "style") {
        const el = nodes.get(op[1]);
        if (el) {
          if (op[3] === null) el.style.removeProperty(op[2]);
          else el.style.setProperty(op[2], op[3]);
        }
      } else if (kind === "text") {
        const el = nodes.get(op[1]);
        if (el) el.textContent = op[2];
      } else if (kind === "focus") {
        nodes.get(op[1])?.focus();
      } else if (kind === "blur") {
        nodes.get(op[1])?.blur();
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

  root.addEventListener("click", (e) => {
    const id = findId(e.target);
    if (id && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify({ type: "click", nodeId: id }));
    }
  });

  root.addEventListener("input", (e) => {
    const id = findId(e.target);
    if (id && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify({ type: "input", nodeId: id, value: e.target.value ?? "" }));
    }
  });
})();
