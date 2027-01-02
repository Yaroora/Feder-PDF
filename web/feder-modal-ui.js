// Shared in-viewer confirmation and notice dialog. Its content never uses HTML.
(() => {
  let active = null, activationKey = null, preparedFocus = null;
  const validValue = value => typeof value === 'string' ||
    typeof value === 'boolean' || (typeof value === 'number' && Number.isFinite(value));
  const text = value => typeof value === 'string' ? value : '';
  const language = () => String(document.documentElement.lang || globalThis.FEDER_LANGUAGE || 'de').split('-')[0];
  const closeLabels = { de: 'Schliessen', en: 'Close', fr: 'Fermer', it: 'Chiudi', es: 'Cerrar' };
  const inputLabels = { de: 'Eingabe', en: 'Input', fr: 'Saisie', it: 'Inserimento', es: 'Entrada' };
  const make = (tag, className, value) => {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (typeof value === 'string') node.textContent = value;
    return node;
  };
  const focusable = element => !!element && element !== document.body && element !== document.documentElement &&
    element.isConnected && !element.disabled && !element.closest('[hidden],[inert]') &&
    element.getClientRects().length > 0 && typeof element.focus === 'function';
  function prepare(id) {
    if (active || !validValue(id) || id === '' || document.querySelector('dialog[open]')) return false;
    const element = document.activeElement;
    preparedFocus = { id, element: focusable(element) ? element : null };
    return true;
  }
  function takePreviousFocus(id) {
    const focus = document.activeElement, previous = preparedFocus;
    preparedFocus = null; // One request may consume this exact reference once.
    // Disabling the native tab strip can move DOM focus to BODY before
    // showModal runs. Prefer the exact pre-disable reference only in that
    // gap, never over a different control the user has since focused.
    if ((focus === document.body || focus === document.documentElement) &&
        previous?.id === id && focusable(previous.element)) return previous.element;
    return focus;
  }
  function restoreFocus(session) {
    const element = session.previousFocus;
    if (!element || !element.isConnected || typeof element.focus !== 'function' ||
        document.querySelector('dialog[open]')) return;
    // showModal/close restores the invoking control automatically. Only fill
    // in the gap if it failed; never steal focus from a newly active control.
    const focus = document.activeElement;
    if (focus !== document.body && focus !== document.documentElement &&
        focus !== element && !session.dialog.contains(focus)) return;
    try { element.focus({ preventScroll: true }); } catch {}
  }
  function finish(session, value, reply = true) {
    if (active !== session || session.finished) return false;
    session.finished = true;
    active = null;
    const input = session.input ? session.input.value : '';
    try { if (session.dialog.open) session.dialog.close(); } catch {}
    session.dialog.remove();
    restoreFocus(session);
    if (reply) {
      try {
        globalThis.chrome?.webview?.postMessage('federModal:' + JSON.stringify({
          id: session.id, value, input
        }));
      } catch {}
    }
    return true;
  }
  function open(model) {
    if (active || !document.body || typeof HTMLDialogElement === 'undefined' ||
        typeof HTMLDialogElement.prototype.showModal !== 'function' ||
        typeof globalThis.chrome?.webview?.postMessage !== 'function' ||
        document.querySelector('dialog[open]')) return false;
    if (!model || !validValue(model.id) || model.id === '' ||
        !validValue(model.cancelValue) || !Array.isArray(model.buttons) ||
        model.buttons.length < 1 || model.buttons.length > 6) return false;
    if (!model.buttons.every(button => button && typeof button.label === 'string' &&
        button.label.trim() && validValue(button.value))) return false;
    const unique = new Set(model.buttons.map(button => button.value));
    if (unique.size !== model.buttons.length) return false;
    const dialog = make('dialog', 'fmodal feder-inline-modal');
    dialog.id = 'federModal';
    dialog.setAttribute('aria-labelledby', 'federModalTitle');
    dialog.setAttribute('aria-describedby', 'federModalDescription');
    dialog.setAttribute('closedby', 'closerequest');
    const header = make('header', 'head studioHead feder-modal-head');
    const heading = make('h2', '', text(model.title));
    heading.id = 'federModalTitle';
    const close = make('button', 'feder-modal-close');
    close.type = 'button';
    close.setAttribute('aria-label', text(model.closeLabel) || closeLabels[language()] || closeLabels.en);
    close.title = close.getAttribute('aria-label');
    const icon = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    icon.setAttribute('viewBox', '0 0 24 24');
    icon.setAttribute('fill', 'none');
    icon.setAttribute('stroke', 'currentColor');
    icon.setAttribute('stroke-width', '1.75');
    icon.setAttribute('stroke-linecap', 'round');
    icon.setAttribute('aria-hidden', 'true');
    const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
    path.setAttribute('d', 'M6 6l12 12M18 6L6 18');
    icon.append(path); close.append(icon); header.append(heading, close);
    const body = make('div', 'feder-modal-body');
    const description = make('p', 'feder-modal-description', text(model.description));
    description.id = 'federModalDescription';
    body.append(description);
    let input = null;
    if (typeof model.inputValue === 'string') {
      input = make('input', 'feder-modal-input');
      input.type = 'text'; input.value = model.inputValue;
      input.setAttribute('aria-label', text(model.inputLabel) || inputLabels[language()] || inputLabels.en);
      body.append(input);
    }
    const footer = make('footer', 'feder-modal-footer');
    const actions = make('div', 'feder-modal-actions');
    footer.append(actions); dialog.append(header, body, footer);
    const session = { id: model.id, dialog, input, finished: false, previousFocus: takePreviousFocus(model.id) };
    const pairs = model.buttons.map(spec => {
      const button = make('button', spec.primary ? 'solid' : '', spec.label);
      button.type = 'button';
      button.addEventListener('click', () => finish(session, spec.value));
      actions.append(button);
      return { spec, button };
    });
    // The invoking code can nominate a safe action. Otherwise prefer cancel,
    // then a non-primary action, before ever defaulting to an acceptance.
    const initial = pairs.find(pair => pair.spec.value === model.initialValue && !pair.spec.primary) ||
      pairs.find(pair => pair.spec.value === model.cancelValue) ||
      pairs.find(pair => !pair.spec.primary) || pairs[0];
    initial.button.autofocus = true;
    const cancel = () => finish(session, model.cancelValue);
    close.addEventListener('click', cancel);
    dialog.addEventListener('cancel', event => { event.preventDefault(); cancel(); });
    // Other Feder code may close the current HTML dialog on Escape. Treat
    // that exactly like the cancel action, not as approval; no double reply.
    dialog.addEventListener('close', cancel);
    active = session;
    try {
      document.body.append(dialog);
      dialog.showModal();
      initial.button.focus({ preventScroll: true });
      return true;
    } catch {
      finish(session, model.cancelValue, false);
      return false;
    }
  }
  function close(id) {
    if (preparedFocus?.id === id) preparedFocus = null;
    return active && active.id === id ? finish(active, null, false) : false;
  }
  // Window-level viewer shortcuts must not act on documents through a modal.
  // These modules install capture listeners in modal/updater/toolbar order.
  // Report matching activation keys to all owners before a modal can stop
  // propagation. A release clears every matching guard; a held key (even a
  // synthetic non-repeat) cannot activate a different control or new dialog.
  function shareActivation(event, release) {
    if (!['Enter',' ','Escape'].includes(event.key)) return;
    const signal = new CustomEvent('federactivation', {detail:{key:event.key,release},cancelable:true});
    if (!window.dispatchEvent(signal)) {event.preventDefault();event.stopImmediatePropagation();}
  }
  window.addEventListener('federactivation', event => {
    if (event.detail?.key !== activationKey) return;
    if (event.detail.release) activationKey = null;
    event.preventDefault();
  });
  window.addEventListener('keydown', event => shareActivation(event,false), true);
  window.addEventListener('keyup', event => shareActivation(event,true), true);
  window.addEventListener('keydown', event => {
    if (!active || !active.dialog.open) {
      // A held confirmation key must not activate the newly restored viewer
      // control after the modal has already closed.
      if (event.key === activationKey) {event.preventDefault();event.stopImmediatePropagation();}
      return;
    }
    if (event.key === 'Escape' && !event.isComposing) {
      event.preventDefault(); event.stopImmediatePropagation();
      if (!event.repeat && activationKey !== event.key) {
        activationKey=event.key;const closeButton=active.dialog.querySelector('.feder-modal-close');closeButton?.click();
      }
      return;
    }
    if ((event.ctrlKey || event.metaKey || event.altKey) && !active.input?.matches(':focus')) event.preventDefault();
    if (['Enter',' '].includes(event.key) && !event.isComposing && event.target instanceof HTMLButtonElement &&
        active.dialog.contains(event.target) && !event.target.disabled && !event.ctrlKey && !event.metaKey && !event.altKey) {
      event.preventDefault();
      if (!event.repeat && activationKey !== event.key) {activationKey=event.key;event.target.click();}
    }
    // Preserve default focus navigation/typing but stop global document actions.
    event.stopImmediatePropagation();
  }, true);
  window.addEventListener('keyup', event=>{
    if(event.key===activationKey){activationKey=null;event.preventDefault();event.stopImmediatePropagation();return;}
    if(active&&active.dialog.open)event.stopImmediatePropagation();
  },true);
  window.addEventListener('blur',()=>{activationKey=null;});
  window.federModal = Object.freeze({ prepare, open, close });
})();
