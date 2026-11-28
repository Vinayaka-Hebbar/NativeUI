(() => {
  const SERVER_RENDER_BATCH = 1;
  const SERVER_ERROR = 2;
  const SERVER_SESSION_EXPIRED = 3;

  const CLIENT_BATCH_ACK = 1;
  const CLIENT_POINTER_EVENT = 2;
  const CLIENT_TEXT_INPUT = 4;
  const CLIENT_SCROLL_CHANGED = 5;

  const POINTER_DOWN = 1;
  const POINTER_UP = 2;
  const POINTER_MOVE = 3;
  const POINTER_LEAVE = 4;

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
  const EDIT_SHOW_PORTAL = 14;
  const EDIT_HIDE_PORTAL = 15;

  const root = document.querySelector("native-ui");
  if (!root) return;

  const sessionId = root.getAttribute("data-session-id") || "";
  const nodes = new Map([[0, root]]);
  const ids = new WeakMap();
  const protocol = location.protocol === "https:" ? "wss:" : "ws:";

  let ws = null;
  let initialized = false;
  let lastBatchId = 0;
  let expired = false;
  let reconnectDelay = 1000;

  const positionPortalArrow = (el, anchor, arrow, arrowPadding) => {
    if (!arrow || !anchor) return;
    requestAnimationFrame(() => {
      if (!el.isConnected || !el.hasAttribute("data-open")) return;
      const pRect = el.getBoundingClientRect();
      const aRect = anchor.getBoundingClientRect();
      const aw = arrow.offsetWidth;
      const ah = arrow.offsetHeight;
      if (pRect.width <= 0 || aw <= 0) return;
      const side = el.getAttribute("data-side") || "bottom";
      const clamp = (v, min, max) => Math.max(min, Math.min(max, v));
      let x = 0;
      let y = 0;
      if (side === "top" || side === "bottom") {
        x = clamp(aRect.left + aRect.width / 2 - pRect.left - aw / 2, arrowPadding, Math.max(arrowPadding, pRect.width - aw - arrowPadding));
        y = side === "top" ? pRect.height - ah / 2 : -ah / 2;
      } else {
        x = side === "left" ? pRect.width - aw / 2 : -aw / 2;
        y = clamp(aRect.top + aRect.height / 2 - pRect.top - ah / 2, arrowPadding, Math.max(arrowPadding, pRect.height - ah - arrowPadding));
      }
      arrow.style.left = `${x}px`;
      arrow.style.top = `${y}px`;
      arrow.style.borderTopWidth = side === "top" || side === "right" ? "0px" : "";
      arrow.style.borderRightWidth = side === "bottom" || side === "right" ? "0px" : "";
      arrow.style.borderBottomWidth = side === "bottom" || side === "left" ? "0px" : "";
      arrow.style.borderLeftWidth = side === "top" || side === "left" ? "0px" : "";
    });
  };

  const showPortal = (el, anchor, arrow, arrowPadding) => {
    if (!el.isConnected) {
      requestAnimationFrame(() => {
        if (el.isConnected && el.hasAttribute("data-open")) showPortal(el, anchor, arrow, arrowPadding);
      });
      return;
    }

    el.setAttribute("popover", "manual");
    if (!el.matches(":popover-open")) {
      el.showPopover(anchor ? { source: anchor } : undefined);
      el._nuiAnchor = anchor;
    } else if (el._nuiAnchor !== anchor) {
      el.hidePopover();
      el.showPopover(anchor ? { source: anchor } : undefined);
      el._nuiAnchor = anchor;
    }
    positionPortalArrow(el, anchor, arrow, arrowPadding);
  };

  const hidePortal = (el) => {
    if (el.matches(":popover-open")) {
      el.hidePopover();
    }
    el._nuiAnchor = null;
  };

  const applyEdits = (batch) => {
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
      } else if (kind === EDIT_SHOW_PORTAL) {
        const el = nodes.get(op[1]);
        if (el) showPortal(el, op[2] ? nodes.get(op[2]) : null, op[3] ? nodes.get(op[3]) : null, op[4] || 0);
      } else if (kind === EDIT_HIDE_PORTAL) {
        const el = nodes.get(op[1]);
        if (el) hidePortal(el);
      }
    }
  };

  const commitStaging = (staging) => {
    for (const attr of staging.attributes) {
      root.setAttribute(attr.name, attr.value);
    }
    root.replaceChildren(...staging.childNodes);
    nodes.set(0, root);
  };

  const buildSocketUrl = () => {
    const params = new URLSearchParams(location.search);
    if (sessionId) params.set("sessionId", sessionId);
    params.set("lastBatchId", String(lastBatchId));
    return `${protocol}//${location.host}/_nativeui/ws?${params.toString()}`;
  };

  const connect = () => {
    if (expired) return;
    ws = new WebSocket(buildSocketUrl());

    ws.addEventListener("open", () => {
      reconnectDelay = 1000;
    });

    ws.addEventListener("message", (event) => {
      const msg = JSON.parse(event.data);
      const messageType = msg[0];
      if (messageType === SERVER_ERROR) {
        console.error("NativeUI server error:", msg[1]);
        return;
      }
      if (messageType === SERVER_SESSION_EXPIRED) {
        expired = true;
        location.reload();
        return;
      }
      if (messageType !== SERVER_RENDER_BATCH) {
        return;
      }

      const batchId = msg[1];
      const batch = msg[2];

      if (!initialized) {
        const staging = document.createElement("native-ui");
        nodes.set(0, staging);
        applyEdits(batch);
        commitStaging(staging);
        initialized = true;
      } else {
        applyEdits(batch);
      }

      lastBatchId = batchId;
      if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify([CLIENT_BATCH_ACK, batchId]));
      }
    });

    ws.addEventListener("close", (event) => {
      if (expired || event.code === 1000) return;
      const delay = reconnectDelay;
      reconnectDelay = Math.min(reconnectDelay * 2, 10000);
      setTimeout(connect, delay);
    });
  };

  connect();

  const findId = (target) => {
    let cur = target;
    while (cur && cur !== root) {
      const id = ids.get(cur);
      if (id !== undefined) return id;
      cur = cur.parentElement;
    }
    return 0;
  };

  const getModifiers = (e) =>
    (e.shiftKey ? 1 : 0) |
    (e.ctrlKey ? 2 : 0) |
    (e.altKey ? 4 : 0) |
    (e.metaKey ? 8 : 0);

  const sendPointer = (kind, e) => {
    const id = findId(e.target);
    if (ws && ws.readyState === WebSocket.OPEN && (id > 0 || e.target === root)) {
      ws.send(JSON.stringify([CLIENT_POINTER_EVENT, id, kind, e.clientX, e.clientY, e.buttons | 0, getModifiers(e)]));
    }
  };

  let lastHoverId = 0;

  root.addEventListener("pointerdown", (e) => sendPointer(POINTER_DOWN, e));
  root.addEventListener("pointerup", (e) => sendPointer(POINTER_UP, e));
  root.addEventListener("pointerover", (e) => {
    const id = findId(e.target);
    if (id !== lastHoverId) {
      lastHoverId = id;
      if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify([CLIENT_POINTER_EVENT, id, POINTER_MOVE, e.clientX, e.clientY, e.buttons | 0, getModifiers(e)]));
      }
    }
  });
  root.addEventListener("pointermove", (e) => {
    if ((e.buttons | 0) !== 0) {
      sendPointer(POINTER_MOVE, e);
    }
  });
  root.addEventListener("pointerleave", (e) => {
    lastHoverId = 0;
    if (ws && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify([CLIENT_POINTER_EVENT, 0, POINTER_LEAVE, e.clientX, e.clientY, 0, getModifiers(e)]));
    }
  });

  root.addEventListener("input", (e) => {
    const id = findId(e.target);
    if (id && ws && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify([CLIENT_TEXT_INPUT, id, e.target.value ?? ""]));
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
      if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify([
          CLIENT_SCROLL_CHANGED,
          id,
          el.scrollLeft,
          el.scrollTop,
          el.scrollWidth,
          el.scrollHeight,
          el.clientWidth,
          el.clientHeight
        ]));
      }
    });
  }, { capture: true, passive: true });
})();
