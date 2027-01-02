import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const src=fs.readFileSync(path.join(root,'web/feder.js'),'utf8').replace(/\r\n/g,'\n');
const i18nPath=process.argv[2]||path.join(root,'web/feder-i18n.js');
const i18n=fs.readFileSync(i18nPath,'utf8');
const rows=JSON.parse(fs.readFileSync(path.join(root,'web/feder-locales.json'),'utf8'));
const statusSrc=src.slice(src.indexOf('let lastStatus=null'),src.indexOf('function changed(){'));
const actionsSrc=src.slice(src.indexOf('const actions={'),src.indexOf('function loadKeys(){'));
const keySrc=src.slice(src.indexOf('function bindKeys(){'),src.indexOf('function pageUnder('));
assert.ok(statusSrc.includes('function status(t)')&&keySrc.includes('if(conflict)'));
const expected={
 de:['de-CH','Gespeichert','Nicht gespeichert','Fehler','Speichern …','Original speichern (Strg+S)','Zuletzt gespeichert am {0}.','Autospeichern ist aktiviert.','Autospeichern ist deaktiviert.','T ist schon für „Textmodus“ belegt.'],
 en:['en-US','Saved','Unsaved','Error','Saving…','Save original (Ctrl+S)','Last saved on {0}.','Autosave is on.','Autosave is off.','T is already assigned to “Text mode”.'],
 fr:['fr-FR','Enregistré','Non enregistré','Erreur','Enregistrement…',"Enregistrer l'original (Ctrl+S)",'Dernier enregistrement le {0}.','Enregistrement auto actif.','Enregistrement auto désactivé.','La touche T est déjà attribuée à « Mode texte ».'],
 it:['it-IT','Salvato','Non salvato','Errore','Salvataggio…','Salva originale (Ctrl+S)','Ultimo salvataggio il {0}.','Salvataggio automatico attivo.','Salvataggio automatico disattivato.','Il tasto T è già assegnato a «Modalità testo».'],
 es:['es-ES','Guardado','Sin guardar','Error','Guardando…','Guardar original (Ctrl+S)','Último guardado el {0}.','Guardado automático activado.','Guardado automático desactivado.','La tecla T ya está asignada a «Modo texto».']
};
globalThis.fetch=async()=>({ok:true,json:async()=>rows});
let pass=0;
function check(condition,label){assert.ok(condition,label);console.log('PASS',label);pass++;}
for(const [lang,values] of Object.entries(expected)){
 globalThis.FEDER_LANGUAGE=lang;
 const {t:tr,locale:federLocale}=await import('data:text/javascript;base64,'+Buffer.from(i18n+'\n// '+lang).toString('base64'));
 const [locale,saved,unsaved,error,saving,command,last,on,off,duplicate]=values;
 const make=()=>({textContent:'',title:'',dataset:{},children:[],replaceChildren(...nodes){this.children=nodes},append(node){this.children.push(node)}});
 const nodes={status:make(),write:make(),keyWarning:make(),resetKeys:make(),showLog:make()};
 const fields=['textTool','pen','mark','rub','rule','rotate','shapes','mouse','cut'].map(action=>({dataset:{action},value:''}));
 nodes.keyGrid={innerHTML:'',querySelectorAll:()=>fields};
 const ctx={tr,federLocale,$:id=>nodes[id],document:{createElement:make},dirty:false,lastSaved:Date.UTC(2027,0,1,13,5,7),autosave:true,localStorage:{federSaveDetail:'date'},stop:e=>{e.stopped=true},showDiagnostics(){},keyHints(){}};
 vm.createContext(ctx);vm.runInContext(statusSrc+actionsSrc+'\nlet bindings=defaultKeys();\n'+keySrc+'\nbindKeys();',ctx);
 const run=s=>vm.runInContext(s,ctx);
 const date=new Intl.DateTimeFormat(locale,{dateStyle:'short',timeStyle:'medium'}).format(ctx.lastSaved),lastText=last.replace('{0}',date);
 run("status('Gespeichert')");
 check(nodes.status.children[0].textContent===saved&&nodes.status.children[1].textContent===date&&nodes.status.title===saved+'. '+lastText+' '+on&&nodes.write.title===command+'. '+nodes.status.title,lang+' exact saved title and locale date');
 ctx.dirty=true;ctx.autosave=false;run("status('Geändert')");
 check(nodes.status.children[0].textContent===unsaved&&nodes.status.title===unsaved+'. '+lastText+' '+off&&nodes.write.title===command+'. '+nodes.status.title,lang+' exact dirty title');
 run("status('Fehler')");
 check(nodes.status.dataset.state==='error'&&nodes.status.children[0].textContent===error&&nodes.status.title===error+'. '+lastText+' '+off,lang+' exact error title');
 run("status('Speichern …')");
 check(nodes.status.dataset.state==='busy'&&nodes.status.children[0].textContent===saving&&nodes.status.title===saving+'. '+lastText+' '+off,lang+' exact pending title');
 const pen=fields[1],e={key:'t',ctrlKey:false,altKey:false,metaKey:false};pen.onkeydown(e);
 check(e.stopped&&pen.value==='S'&&nodes.keyWarning.textContent===duplicate,lang+' localized duplicate warning, binding unchanged');
 pen.onkeydown({key:'q'});check(pen.value==='Q'&&nodes.keyWarning.textContent==='',lang+' valid alternate key unchanged behavior');
}
console.log('LOCALE LABELS TOTAL',pass,'pass 0 fail');
