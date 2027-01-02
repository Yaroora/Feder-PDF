// Feder update centre: non-modal, host-driven UI.
const phases = new Set(['idle','checking','offer','downloading','verifying','ready','notice','error']);
const ongoing = new Set(['checking','downloading','verifying','ready']);
const language = () => {
  const l = String(globalThis.FEDER_LANGUAGE || 'de').split('-')[0];
  return ['de','en','fr','it','es'].includes(l) ? l : 'de';
};
const copy = {
  de:{close:'Schliessen',checking:'Nach Updates suchen',offer:'Update verfügbar',downloading:'Update wird geladen',verifying:'Update wird geprüft',ready:'Update bereit',notice:'Updates',error:'Update fehlgeschlagen',accept:'Jetzt herunterladen',later:'Später',hide:'Im Hintergrund',cancel:'Abbrechen',restart:'Jetzt neu starten',dismiss:'OK',skip:'Dieses Update überspringen',progress:'Downloadfortschritt',show:'Update anzeigen'},
  en:{close:'Close',checking:'Checking for updates',offer:'Update available',downloading:'Downloading update',verifying:'Verifying update',ready:'Update ready',notice:'Updates',error:'Update failed',accept:'Download now',later:'Later',hide:'In background',cancel:'Cancel',restart:'Restart now',dismiss:'OK',skip:'Skip this update',progress:'Download progress',show:'Show update'},
  fr:{close:'Fermer',checking:'Recherche de mises à jour',offer:'Mise à jour disponible',downloading:'Téléchargement',verifying:'Vérification',ready:'Mise à jour prête',notice:'Mises à jour',error:'Échec de la mise à jour',accept:'Télécharger',later:'Plus tard',hide:'En arrière-plan',cancel:'Annuler',restart:'Redémarrer',dismiss:'OK',skip:'Ignorer cette version',progress:'Progression du téléchargement',show:'Afficher la mise à jour'},
  it:{close:'Chiudi',checking:'Ricerca aggiornamenti',offer:'Aggiornamento disponibile',downloading:'Download aggiornamento',verifying:'Verifica aggiornamento',ready:'Aggiornamento pronto',notice:'Aggiornamenti',error:'Aggiornamento non riuscito',accept:'Scarica ora',later:'Più tardi',hide:'In background',cancel:'Annulla',restart:'Riavvia ora',dismiss:'OK',skip:'Ignora questa versione',progress:'Avanzamento download',show:'Mostra aggiornamento'},
  es:{close:'Cerrar',checking:'Buscando actualizaciones',offer:'Actualización disponible',downloading:'Descargando actualización',verifying:'Verificando actualización',ready:'Actualización lista',notice:'Actualizaciones',error:'Error de actualización',accept:'Descargar ahora',later:'Más tarde',hide:'En segundo plano',cancel:'Cancelar',restart:'Reiniciar ahora',dismiss:'Aceptar',skip:'Omitir esta versión',progress:'Progreso de descarga',show:'Mostrar actualización'}
};
const tr = key => copy[language()][key] || key;
const xIcon = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6"/></svg>';
const downloadIcon = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5"/></svg>';
const readyIcon = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 4 4 10-10"/></svg>';
const shell = document.createElement('div');
shell.id = 'federUpdateCentre';
shell.hidden = true;
shell.innerHTML = `
 <aside id="federUpdatePanel" aria-labelledby="federUpdateTitle" hidden>
  <div class="fupdate-head">
   <h2 id="federUpdateTitle" aria-live="polite" aria-atomic="true"></h2>
   <button type="button" id="federUpdateClose" class="fupdate-close">${xIcon}</button>
  </div>
  <div class="fupdate-body">
   <div id="federUpdateVersion" class="fupdate-version" hidden></div>
   <p id="federUpdateDescription" class="fupdate-description" hidden></p>
   <div id="federUpdateProgress" class="fupdate-progress" hidden>
    <div class="fupdate-progress-row">
     <div class="fupdate-track" id="federUpdateTrack" role="progressbar" aria-valuemin="0" aria-valuemax="100">
      <div id="federUpdateFill" class="fupdate-fill"></div>
     </div>
     <output id="federUpdatePercent" class="fupdate-percent" aria-hidden="true"></output>
    </div>
    <div id="federUpdateBytes" class="fupdate-bytes" hidden></div>
   </div>
   <label id="federUpdateSkipRow" class="fupdate-skip" hidden><input type="checkbox" id="federUpdateSkip"><span id="federUpdateSkipLabel"></span></label>
  </div>
  <div class="fupdate-footer" id="federUpdateFooter">
   <button id="federUpdateSecondary" class="fupdate-secondary" type="button" hidden></button>
   <button id="federUpdatePrimary" class="fupdate-primary" type="button" hidden></button>
  </div>
 </aside>
 <button type="button" id="federUpdateIndicator" aria-controls="federUpdatePanel" hidden>
  <span class="fupdate-indicator-icon" aria-hidden="true"></span><span id="federUpdateIndicatorText"></span>
 </button>`;
document.body.append(shell);
const $ = id => shell.querySelector('#' + id);
const panel = $('federUpdatePanel');
const indicator = $('federUpdateIndicator');
const close = $('federUpdateClose');
const primary = $('federUpdatePrimary');
const secondary = $('federUpdateSecondary');
const skip = $('federUpdateSkip');
const footer = $('federUpdateFooter');
const progress = $('federUpdateProgress');
const track = $('federUpdateTrack');
const title = $('federUpdateTitle');
let model = null;
let localSkip = false;
let pending = '';
let visibilityOverride = null;
const string = value => typeof value === 'string' ? value : '';
function write(node, value) {
  if (node.textContent !== value) node.textContent = value;
}
function showText(node, value) {
  const text = string(value).trim();
  write(node, text);
  node.hidden = !text;
}
function styleAction(node, action, label) {
  node.hidden = !action;
  node.dataset.action = action || '';
  if (action) write(node, string(label) || tr(action));
  node.disabled = pending === action && !!action;
}
function render() {
  if (!model || !phases.has(model.kind) || model.kind === 'idle') {
    shell.hidden = true; panel.hidden = true; indicator.hidden = true;
    return;
  }
  const kind = model.kind;
  const open = model.open === true;
  panel.dataset.kind = kind;
  const caption = string(model.title) || tr(kind);
  write(title, caption);
  const closeAction = kind === 'offer' ? 'later' : ongoing.has(kind) ? 'hide' : 'dismiss';
  close.dataset.action = closeAction;
  // Closing a transfer hides only its UI. Cancellation is always explicit.
  close.title = closeAction === 'hide' ? string(model.hideLabel) || tr('hide') : tr('close');
  close.setAttribute('aria-label', close.title);
  showText($('federUpdateVersion'), model.version);
  showText($('federUpdateDescription'), model.description);
  $('federUpdateSkipRow').hidden = kind !== 'offer';
  if (kind === 'offer') {
    skip.checked = localSkip;
    write($('federUpdateSkipLabel'), string(model.skipLabel) || tr('skip'));
  }
  const percentValue = typeof model.percent === 'number' && Number.isFinite(model.percent) ? Math.max(0,Math.min(100,model.percent)) : null;
  // Do not display an invented percentage or animate beyond the host's value.
  const actual = percentValue !== null && (kind === 'downloading' || kind === 'verifying');
  progress.hidden = !actual;
  if (actual) {
    const percent = Math.floor(percentValue);
    $('federUpdateFill').style.width = percentValue + '%';
    write($('federUpdatePercent'), percent + '%');
    track.setAttribute('aria-valuenow', String(percent));
    track.setAttribute('aria-label', tr('progress'));
    showText($('federUpdateBytes'), model.bytesText);
  } else {
    $('federUpdateFill').style.width = '0';
    write($('federUpdatePercent'), '');
    track.removeAttribute('aria-valuenow');
    $('federUpdateBytes').hidden = true;
  }
  if (kind === 'offer') {
    styleAction(secondary,'later',model.secondary);
    styleAction(primary,'accept',model.primary);
  } else if (kind === 'ready') {
    styleAction(secondary,'hide',model.secondary || model.hideLabel);
    styleAction(primary,'restart',model.primary);
  } else if (kind === 'checking' || kind === 'downloading' || kind === 'verifying') {
    // The ordinary close control and hide button both preserve the download.
    styleAction(secondary,string(model.cancel) ? 'cancel' : '',model.cancel);
    styleAction(primary,'hide',model.hideLabel || model.secondary);
  } else {
    styleAction(secondary,'','');
    styleAction(primary,'dismiss',model.primary);
  }
  footer.hidden = primary.hidden && secondary.hidden;
  const displayIndicator = !open && (ongoing.has(kind) || (model.indicator !== false && !!model.indicator));
  const indicatorCaption = string(model.indicator) || caption;
  if (displayIndicator) {
    write($('federUpdateIndicatorText'), indicatorCaption);
    indicator.querySelector('.fupdate-indicator-icon').innerHTML = kind === 'ready' ? readyIcon : downloadIcon;
    indicator.title = tr('show') + ': ' + indicatorCaption;
    indicator.setAttribute('aria-label', indicator.title);
    indicator.dataset.kind = kind;
  }
  panel.hidden = !open;
  indicator.hidden = !displayIndicator;
  shell.hidden = !open && !displayIndicator;
}
function apply(next, authoritative = false) {
  if (!next || typeof next !== 'object' || !phases.has(next.kind)) return;
  const same = model && model.id === next.id && model.kind === next.kind;
  // Broadcast refreshes from other tabs do not overwrite an unsent local choice.
  if (!same) {
    localSkip = !!next.skip;
    pending = '';
    visibilityOverride = null;
  } else if (authoritative) {
    // Native tab activation/rejected action carries the settled host state.
    // Clear stale optimistic intent, but keep an unsent checkbox choice.
    pending = '';
    visibilityOverride = null;
  }
  model = {...next};
  if (same && visibilityOverride !== null) {
    // Ignore a stale transfer refresh that was queued before the hide/show click.
    if (next.open === visibilityOverride) {
      visibilityOverride = null;
      if (['hide','show','dismiss','later'].includes(pending)) pending = '';
    } else {
      model.open = visibilityOverride;
      if (pending === 'later' || pending === 'dismiss') model.indicator = false;
    }
  }
  render();
}
function act(action) {
  if (!model || !action || model.kind === 'idle') return;
  const kind = model.kind;
  const allowed = kind === 'offer' ? ['accept','later','show'] :
    kind === 'ready' ? ['restart','hide','show'] :
    ['checking','downloading','verifying'].includes(kind) ? ['hide','show','cancel'] : ['dismiss','show'];
  if (!allowed.includes(action) || pending === action) return;
  localSkip = kind === 'offer' ? skip.checked : localSkip;
  const payload = {id:model.id,action,skip:localSkip};
  // Do not wait for the asynchronous native handler to un-obstruct the work area.
  if (['later','hide','dismiss'].includes(action)) {
    model.open = false;
    visibilityOverride = false;
    if (action !== 'hide') model.indicator = false;
  } else if (action === 'show') {
    model.open = true;
    visibilityOverride = true;
  }
  pending = action;
  render();
  try {
    globalThis.chrome?.webview?.postMessage('federUpdate:' + JSON.stringify(payload));
  } catch {
    pending = '';
    render();
  }
}
close.addEventListener('click', () => act(close.dataset.action));
primary.addEventListener('click', () => act(primary.dataset.action));
secondary.addEventListener('click', () => act(secondary.dataset.action));
indicator.addEventListener('click', () => {
  act('show');
});
// A focused updater control must never run PDF editing shortcuts. The card
// remains non-modal: keys elsewhere still reach the viewer normally.
window.addEventListener('keydown', event => {
  if (!shell.contains(event.target)) return;
  event.stopImmediatePropagation();
  if (event.key === 'Escape' && !panel.hidden) {
    event.preventDefault();
    act(close.dataset.action);
  }
}, true);
skip.addEventListener('change', () => { localSkip = skip.checked; });
globalThis.chrome?.webview?.addEventListener('message', event => {
  if (event.data?.action === 'federUpdateUI') apply(event.data.model,event.data.authoritative === true);
});
// Allows isolated native viewer tests to verify exactly the production component.
window.federUpdateUi = Object.freeze({apply});
