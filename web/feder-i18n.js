// Feder UI localization. Document content and user-created names are never translated.
const allowed=['de','en','fr','it','es'];
export const language=allowed.includes(globalThis.FEDER_LANGUAGE)?globalThis.FEDER_LANGUAGE:'de';
export const locale=({de:'de-CH',en:'en-US',fr:'fr-FR',it:'it-IT',es:'es-ES'})[language];
const column=allowed.indexOf(language);
let rows=[];
try{const response=await fetch('./feder-locales.json');if(response.ok)rows=await response.json()}catch{}
// A missing or malformed optional translation must not prevent the viewer
// module from loading. Keep every valid selected-language row and fall back
// to the original source for absent keys, including partially valid data.
const dict=new Map();
if(Array.isArray(rows))for(const row of rows){
 if(!Array.isArray(row)||typeof row[0]!=='string'||typeof row[column]!=='string'||!row[0].trim()||!row[column].trim())continue;
 dict.set(row[0].trim(),row[column]);
}
const dyn={
 en:{seconds:'seconds',minute:'minute',minutes:'minutes',page:'Page',of:'of',selected:n=>n===1?'page selected':'pages selected',range:n=>'Enter pages from 1 to '+n+'.',saveAuto:b=>'Save – Autosave '+(b?'on':'off'),last:'Last saved on ',autoOn:'Autosave is on.',autoOff:'Autosave is off.',backup:'Backups on this PC use ',diagnostic:'Recent actions in this tab. No filenames or text contents.'},
 fr:{seconds:'secondes',minute:'minute',minutes:'minutes',page:'Page',of:'sur',selected:n=>n===1?'page sélectionnée':'pages sélectionnées',range:n=>'Saisissez des pages de 1 à '+n+'.',saveAuto:b=>'Enregistrer – Auto '+(b?'actif':'désactivé'),last:'Dernier enregistrement le ',autoOn:'Enregistrement auto actif.',autoOff:'Enregistrement auto désactivé.',backup:'Les sauvegardes sur ce PC occupent ',diagnostic:'Dernières actions de cet onglet. Aucun nom de fichier ni contenu.'},
 it:{seconds:'secondi',minute:'minuto',minutes:'minuti',page:'Pagina',of:'di',selected:n=>n===1?'pagina selezionata':'pagine selezionate',range:n=>'Inserisci pagine da 1 a '+n+'.',saveAuto:b=>'Salva – Auto '+(b?'attivo':'disattivato'),last:'Ultimo salvataggio il ',autoOn:'Salvataggio automatico attivo.',autoOff:'Salvataggio automatico disattivato.',backup:'I backup su questo PC occupano ',diagnostic:'Ultime azioni nella scheda. Nessun nome file o contenuto.'},
 es:{seconds:'segundos',minute:'minuto',minutes:'minutos',page:'Página',of:'de',selected:n=>n===1?'página seleccionada':'páginas seleccionadas',range:n=>'Introduce páginas de 1 a '+n+'.',saveAuto:b=>'Guardar – Automático '+(b?'activado':'desactivado'),last:'Último guardado el ',autoOn:'Guardado automático activado.',autoOff:'Guardado automático desactivado.',backup:'Las copias de este PC ocupan ',diagnostic:'Últimas acciones de esta pestaña. Sin nombres ni contenido.'}
};
const prefixes=['Auswahl konnte nicht übernommen werden. ','Form konnte nicht übernommen werden. ','Linie konnte nicht gezeichnet werden. ','Update konnte nicht geladen werden. ','Update-Prüfung nicht erfolgreich. ','Neues Update: Feder '];
export function t(value){
 if(typeof value!=='string'||language==='de'||!value.trim())return value;
 const start=value.match(/^\s*/)[0],end=value.match(/\s*$/)[0],s=value.trim(),d=dyn[language];
 if(dict.has(s))return start+dict.get(s).trim()+end;
 let m;
 if((m=s.match(/^(\d+) (Sekunden|Minute|Minuten)$/)))return m[1]+' '+d[({Sekunden:'seconds',Minute:'minute',Minuten:'minutes'})[m[2]]];
 if((m=s.match(/^Seite (\d+) von (\d+)$/)))return d.page+' '+m[1]+' '+d.of+' '+m[2];
 if((m=s.match(/^(\d+) Seiten? ausgewählt$/)))return m[1]+' '+d.selected(+m[1]);
 if((m=s.match(/^Seiten von 1 bis (\d+) eingeben\.$/)))return d.range(m[1]);
 if((m=s.match(/^Speichern [–-] Autospeichern (an|aus)$/)))return d.saveAuto(m[1]==='an');
 if((m=s.match(/^Feder ([\d.]+)\. Letzte Aktionen in diesem Tab\. Ohne Dateinamen und Textinhalte\.$/)))return 'Feder '+m[1]+'. '+d.diagnostic;
 if((m=s.match(/^Alle Sicherungen auf diesem PC belegen (.+)$/)))return d.backup+m[1];
 if((m=s.match(/^(.+) \(([A-Z0-9]+)\)$/))&&dict.has(m[1]))return dict.get(m[1])+' ('+m[2]+')';
 if(s.includes('Zuletzt gespeichert am ')||s.includes('Autospeichern ist aktiviert.')||s.includes('Autospeichern ist deaktiviert.')){
   return s.replace('Gespeichert.',(dict.get('Gespeichert')??'Gespeichert')+'.').replace('Original speichern (Strg+S)',dict.get('Original speichern (Strg+S)')??'Original speichern (Strg+S)').replace('Zuletzt gespeichert am ',d.last).replace('Autospeichern ist aktiviert.',d.autoOn).replace('Autospeichern ist deaktiviert.',d.autoOff);
 }
 for(const p of prefixes){
   const prefix=p.trim();
   if(!s.startsWith(prefix)||!dict.has(prefix))continue;
   const tail=s.slice(prefix.length).trimStart();
   // Translate only a known complete error key. Keep arbitrary worker errors,
   // file locations and other dynamic details exactly as received.
   const detail=dict.has(tail)?dict.get(tail).trim():tail;
   return start+dict.get(prefix).trimEnd()+(detail?' '+detail:'')+end;
 }
 return value;
}
const ids=new Set(['fed','tools','format','welcome','notice','settings','printDesk','diagnostics','cutbar','guide','shapeBar','federLoad','multiBox','objectBox','signatureDialog','addSignatureDialog','editSignatureDialog']);
const excluded='[contenteditable=true],.annotationEditorLayer,.annotationLayer,.textLayer,#pdName,#pdPaper,pre,[data-feder-user-content]';
const attributes=['title','aria-label','placeholder'];
const attached=new WeakSet();
function node(n){
 if(n.nodeType===3){const p=n.parentElement;if(!p||p.closest(excluded))return;const next=t(n.nodeValue);if(next!==n.nodeValue)n.nodeValue=next;return}
 if(n.nodeType!==1||n.closest(excluded))return;
 for(const attr of attributes){if(n.hasAttribute(attr)){const old=n.getAttribute(attr),next=t(old);if(next!==old)n.setAttribute(attr,next)}}
 for(const child of n.childNodes)node(child);
}
function observe(root){
 if(!root||attached.has(root))return;attached.add(root);node(root);
 const observer=new MutationObserver(records=>{for(const m of records){if(m.type==='characterData')node(m.target);else if(m.type==='attributes'){const e=m.target;if(!e.closest(excluded)){const old=e.getAttribute(m.attributeName),next=t(old);if(next!==old)e.setAttribute(m.attributeName,next)}}else for(const added of m.addedNodes)node(added)}});
 observer.observe(root,{childList:true,subtree:true,characterData:true,attributes:true,attributeFilter:attributes});
}
export function init(){
 document.documentElement.dataset.federLocale=language;document.documentElement.lang=locale;
 if(language==='de')return;
 for(const id of ids)observe(document.getElementById(id));
 const watcher=new MutationObserver(records=>{for(const m of records)for(const n of m.addedNodes){if(n.nodeType!==1)continue;if(ids.has(n.id))observe(n);if(n.id==='mainContainer'||n.tagName==='DIALOG')for(const id of ids)observe(n.querySelector('#'+id));}});
 watcher.observe(document.body,{childList:true});const main=document.getElementById('mainContainer');if(main)watcher.observe(main,{childList:true});
}
