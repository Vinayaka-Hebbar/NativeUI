// @ts-check

export class WindowInterop {
  /**
   * Opens a browser popup window and prepares its document and root container when no URL is given.
   *
   * @param {string | null} url Optional route URL to load in the popup window.
   * @param {string} title The initial window title.
   * @param {number} width The requested window width in CSS pixels.
   * @param {number} height The requested window height in CSS pixels.
   * @param {() => void} onClosed Invoked once when the popup window closes.
   * @returns {{ popup: Window, container: HTMLElement | null, close: () => void } | null} The window handle, or null if blocked.
   */
  static openWindow(url, title, width, height, onClosed) {
    const w = Math.max(100, Math.round(width));
    const h = Math.max(100, Math.round(height));
    const popup = window.open(url ?? "", "_blank", `popup,width=${w},height=${h}`);
    if (!popup) {
      return null;
    }

    let container = null;
    if (!url) {
      const doc = popup.document;
      doc.open();
      doc.write("<!doctype html><html><head><meta charset=\"utf-8\"></head><body></body></html>");
      doc.close();
      doc.title = title ?? "";
      doc.documentElement.style.height = "100%";
      doc.body.style.margin = "0";
      doc.body.style.height = "100%";
      doc.body.style.overflow = "hidden";

      for (const node of document.head.querySelectorAll('link[rel="stylesheet"], style')) {
        doc.head.appendChild(doc.importNode(node, true));
      }

      const adopted = [];
      for (const sheet of document.adoptedStyleSheets) {
        try {
          const clone = new popup.CSSStyleSheet();
          const cssText = Array.from(sheet.cssRules, (rule) => rule.cssText).join("\n");
          clone.replaceSync(cssText);
          adopted.push(clone);
        } catch {
          // Ignore cross-origin sheets that cannot read cssRules.
        }
      }
      doc.adoptedStyleSheets = adopted;

      container = doc.createElement("div");
      container.id = "app";
      container.style.width = "100%";
      container.style.height = "100%";
      doc.body.appendChild(container);
    }

    let notified = false;
    const notifyClosed = () => {
      if (notified) {
        return;
      }
      notified = true;
      popup.removeEventListener("beforeunload", notifyClosed);
      popup.removeEventListener("pagehide", notifyClosed);
      onClosed();
    };
    popup.addEventListener("beforeunload", notifyClosed);
    popup.addEventListener("pagehide", notifyClosed);

    return {
      popup,
      container,
      close() {
        if (!popup.closed) {
          popup.close();
        }
        notifyClosed();
      },
    };
  }

  /**
   * Returns the root container element inside an opened browser window.
   *
   * @param {{ container?: HTMLElement } | null} handle The window handle.
   * @returns {HTMLElement | null} The container element.
   */
  static getWindowContainer(handle) {
    return handle?.container ?? null;
  }

  /**
   * Updates the document title of an opened browser window.
   *
   * @param {{ popup?: Window } | null} handle The window handle.
   * @param {string} title The new title.
   * @returns {void}
   */
  static setWindowTitle(handle, title) {
    if (handle?.popup && !handle.popup.closed) {
      handle.popup.document.title = title ?? "";
    }
  }

  /**
   * Closes an opened browser window.
   *
   * @param {{ close?: () => void } | null} handle The window handle.
   * @returns {void}
   */
  static closeWindow(handle) {
    handle?.close();
  }
}
