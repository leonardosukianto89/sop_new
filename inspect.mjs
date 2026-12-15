import fs from 'node:fs/promises';
import { FileBlob, SpreadsheetFile } from '@oai/artifact-tool';
const input = await FileBlob.load('C:/private/project/sop_new/SOP/document/UAT.xlsx');
const wb = await SpreadsheetFile.importXlsx(input);
console.log((await wb.inspect({kind:'workbook,sheet,table', maxChars:12000, tableMaxRows:12, tableMaxCols:12, tableMaxCellChars:120})).ndjson);
for (const s of wb.worksheets.items) {
  console.log('SHEET', s.name);
  console.log((await wb.inspect({kind:'region', sheetId:s.name, range:'A1:Z80', maxChars:20000})).ndjson);
  for (let r=2;r<=327;r++) {
    const vals=s.getRange(`A${r}:K${r}`).values[0];
    const blanks=vals.map((v,i)=>v==null||v===''?i:null).filter(i=>i!=null);
    if (blanks.length) console.log('BLANKROW',r,JSON.stringify(vals), 'blanks', blanks);
  }
}
