// Builds concept.html (the review page, standalone) from page.src.html + engine.js + models.js.
// usage: node docs/enemy-rework/mock/build.js     then open docs/enemy-rework/mock/concept.html
const fs = require('fs'), path = require('path'), at = f => path.join(__dirname, f);
const page = fs.readFileSync(at('page.src.html'), 'utf8').replace('/*ENGINE*/', () => fs.readFileSync(at('engine.js'), 'utf8')).replace('/*MODELS*/', () => fs.readFileSync(at('models.js'), 'utf8'));
fs.writeFileSync(at('concept.html'), '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0}img{max-width:100%}</style></head><body>\n' + page + '\n</body></html>\n');
console.log('wrote', at('concept.html'));
