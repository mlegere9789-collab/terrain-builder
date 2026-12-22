const { chromium } = require('playwright');
(async()=>{
  const b = await chromium.launch(); const p = await b.newPage();
  await p.goto('file://'+process.argv[2]);
  await p.pdf({path:process.argv[3],format:'A4',printBackground:true,displayHeaderFooter:true,
    headerTemplate:'<div></div>',
    footerTemplate:'<div style="font-size:8px;width:100%;text-align:center;color:#666">Terrain Builder: tutorial guide for Windows 11 &nbsp;|&nbsp; page <span class="pageNumber"></span> of <span class="totalPages"></span></div>',
    margin:{top:'20mm',bottom:'20mm',left:'18mm',right:'18mm'}});
  await b.close();
})();
