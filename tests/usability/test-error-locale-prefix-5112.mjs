import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const root=process.argv[2]||path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const src=fs.readFileSync(path.join(root,'web/feder-i18n.js'),'utf8').replace(/\r\n/g,'\n');
const rows=JSON.parse(fs.readFileSync(path.join(root,'web/feder-locales.json'),'utf8'));
globalThis.fetch=async()=>({ok:true,json:async()=>rows});
const expected={
 de:['Auswahl konnte nicht übernommen werden. Keine gültige Auswahl.','Form konnte nicht übernommen werden. Element nicht unterstützt.','Linie konnte nicht gezeichnet werden. Seite gewechselt.','Auswahl konnte nicht übernommen werden. Bild konnte nicht übernommen werden.','Auswahl konnte nicht übernommen werden.'],
 en:['Could not apply the selection. Invalid selection.','Could not add the shape. Unsupported item.','Could not draw the line. Page changed.','Could not apply the selection. Could not import the image.','Could not apply the selection.'],
 fr:['Impossible d’appliquer la sélection. Sélection non valide.','Impossible d’ajouter la forme. Élément non pris en charge.','Impossible de tracer la ligne. Page changée.','Impossible d’appliquer la sélection. Impossible d’importer l’image.','Impossible d’appliquer la sélection.'],
 it:['Impossibile applicare la selezione. Selezione non valida.','Impossibile aggiungere la forma. Elemento non supportato.','Impossibile disegnare la linea. Pagina cambiata.','Impossibile applicare la selezione. Impossibile importare l’immagine.','Impossibile applicare la selezione.'],
 es:['No se pudo aplicar la selección. Selección no válida.','No se pudo añadir la forma. Elemento no compatible.','No se pudo dibujar la línea. Página cambiada.','No se pudo aplicar la selección. No se pudo importar la imagen.','No se pudo aplicar la selección.']
};
const inputs=expected.de.slice(0,4),detail='Worker Error: C:\\Synthetic\\fixture.pdf {0}';
let pass=0;
for(const [lang,output] of Object.entries(expected)){
 globalThis.FEDER_LANGUAGE=lang;
 const {t}=await import('data:text/javascript;base64,'+Buffer.from(src+'\n// '+lang).toString('base64'));
 for(let i=0;i<4;i++){assert.equal(t(inputs[i]),output[i]);pass++;}
 assert.equal(t('  '+inputs[0]+'  '),'  '+output[0]+'  ');pass++;
 assert.equal(t('Auswahl konnte nicht übernommen werden. '+detail),output[4]+' '+detail);pass++;
 console.log('PASS',lang,'known prefixes/suffixes, whitespace and exact unknown detail');
}
console.log('ERROR LOCALE PREFIX TOTAL',pass,'pass 0 fail');
