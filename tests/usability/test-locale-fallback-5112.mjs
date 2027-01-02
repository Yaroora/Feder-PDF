// Load the actual i18n module with different local fetch results; no network or DOM.
import fs from 'node:fs';
import assert from 'node:assert/strict';
const source=fs.readFileSync(new URL('../../web/feder-i18n.js',import.meta.url),'utf8');
const rows=JSON.parse(fs.readFileSync(new URL('../../web/feder-locales.json',import.meta.url),'utf8'));
const base='data:text/javascript;base64,'+Buffer.from(source).toString('base64');let seq=0,pass=0;
const originalFetch=globalThis.fetch,originalLang=globalThis.FEDER_LANGUAGE;
async function load(lang,body,exception=false){globalThis.FEDER_LANGUAGE=lang;globalThis.fetch=async()=>{if(exception)throw Error('synthetic unavailable locale');return {ok:true,json:async()=>body}};return import(base+'#'+(++seq));}
function check(ok,label){assert.ok(ok,label);console.log('PASS',label);pass++;}
try{
 const languages=['de','en','fr','it','es'];
 for(const [i,lang] of languages.entries()){
  const {t,language}=await load(lang,rows);check(language===lang,lang+' selected language unchanged');
  for(const key of ['Stift','Einstellungen','Version {0}','Gruppe']){
   const expected=rows.filter(r=>r[0].trim()===key).at(-1)[i].trim();
   check(t('  '+key+' \n')==='  '+expected+' \n',lang+' preserves valid '+key+' translation, format token and whitespace');
  }
 }
 let {t}=await load('en',{malformed:'object'});check(t('Stift')==='Stift'&&t('Seite 2 von 3')==='Page 2 of 3','malformed root falls back to source while dynamic translations remain');
 ({t}=await load('fr',[null,[],['Stift','Pen','Stylo'],['Marker','Marker',null],['Stift','Pen',null],['','Bad','Bad']]));
 check(t('Stift')==='Stylo'&&t('Marker')==='Marker','partially valid rows retain available translation and skip missing selected cell');
 ({t}=await load('en',null,true));
 const tooltip=t('Gespeichert. Original speichern (Strg+S) Zuletzt gespeichert am 10:00 Autospeichern ist aktiviert.');
 check(!tooltip.includes('undefined')&&tooltip.includes('Gespeichert.')&&tooltip.includes('Original speichern (Strg+S)')&&tooltip.includes('Last saved on 10:00')&&tooltip.includes('Autosave is on.'),'missing local resource keeps safe source fragments and valid dynamic tooltip phrases');
 ({t}=await load('en',[['Gespeichert','Saved'],['Original speichern (Strg+S)','Save original (Ctrl+S)']]));
 const translated=t('Gespeichert. Original speichern (Strg+S) Zuletzt gespeichert am 10:00 Autospeichern ist deaktiviert.');
 check(translated.includes('Saved.')&&translated.includes('Save original (Ctrl+S)')&&translated.includes('Last saved on 10:00')&&translated.includes('Autosave is off.'),'valid tooltip dictionary fragments remain translated');
 ({t}=await load('en',[['Version {0}','Version {0}'],['Form konnte nicht übernommen werden. ','Could not create shape. ']]));
 check(t('Version {0}')==='Version {0}'&&t('Form konnte nicht übernommen werden. X+Y')==='Could not create shape. X+Y','format placeholders and error detail preserved');
 console.log('TOTAL',pass,'pass 0 fail');
}finally{globalThis.fetch=originalFetch;if(originalLang===undefined)delete globalThis.FEDER_LANGUAGE;else globalThis.FEDER_LANGUAGE=originalLang;}
