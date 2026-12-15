import { FileBlob, SpreadsheetFile } from '@oai/artifact-tool';
const input = await FileBlob.load('C:/private/project/sop_new/outputs/uat_completed/UAT_completed.xlsx');
const wb = await SpreadsheetFile.importXlsx(input);
const s = wb.worksheets.getItem('UAT');
s.getRange('I3:I4').values = [['Belum ada bug dicatat; isi setelah eksekusi UAT.'],['Belum ada bug dicatat; isi setelah eksekusi UAT.']];
const out = await SpreadsheetFile.exportXlsx(wb);
await out.save('C:/private/project/sop_new/outputs/uat_completed/UAT_completed.xlsx');
console.log((await wb.inspect({kind:'table',sheetId:'UAT',range:'A3:K4',include:'values,formulas',tableMaxRows:2,tableMaxCols:11,maxChars:5000})).ndjson);
