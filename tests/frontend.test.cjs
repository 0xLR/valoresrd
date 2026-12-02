const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const root = path.join(__dirname, '../src/ValoresRD/wwwroot');

// A DOM test double for the controller; real browser layout is a separate check.
class Element {
  constructor(tag = 'div') {
    this.tagName = tag;
    this.children = [];
    this.value = '';
    this.handlers = {};
    this.classes = new Set();
    this.classList = { add: name => this.classes.add(name), remove: name => this.classes.delete(name) };
  }
  append(...children) {
    this.children.push(...children);
    if (this.tagName === 'select' && !this.value) this.value = children[0]?.value || '';
  }
  replaceChildren(...children) { this.children = []; if (this.tagName === 'select') this.value = ''; this.append(...children); }
  addEventListener(name, fn) { (this.handlers[name] ||= []).push(fn); }
  async fire(name) { for (const fn of this.handlers[name] || []) await fn({ preventDefault() {}, target: this }); }
  createCaption() { const e = new Element('caption'); this.append(e); return e; }
  createTHead() { const e = new Element('thead'); this.append(e); return e; }
  createTBody() { const e = new Element('tbody'); this.append(e); return e; }
  insertRow() { const e = new Element('tr'); this.append(e); return e; }
  reportValidity() { return this.valid !== false; }
  scrollIntoView() {}
  showModal() { this.open = true; }
  close() { this.open = false; }
  click() { this.clicked = true; }
  remove() { this.removed = true; }
}

function setup() {
  const html = fs.readFileSync(path.join(root, 'index.html'), 'utf8');
  const elements = new Map();
  for (const match of html.matchAll(/<(\w+)\b([^>]*\bid="([^"]+)"[^>]*)>/g)) {
    assert(!elements.has(match[3]), `Duplicate id: ${match[3]}`);
    const e = new Element(match[1]);
    for (const name of ['value', 'min', 'max', 'step']) e[name] = match[2].match(new RegExp(`\\b${name}="([^"]*)"`))?.[1] || '';
    for (const name of ['checked', 'disabled', 'required', 'hidden']) e[name] = new RegExp(`\\b${name}\\b`).test(match[2]);
    elements.set(match[3], e);
  }
  const calls = [], downloads = [];
  let response;
  const context = {
    document: { getElementById: id => { assert(elements.has(id), `Missing DOM id: ${id}`); return elements.get(id); }, createElement: tag => new Element(tag), body: new Element('body') },
    window: { matchMedia: () => ({ matches: false }) },
    Intl, Date, Math, Number, Array, Set, Error, Blob,
    requestAnimationFrame: fn => fn(), setTimeout: fn => fn(),
    URL: { createObjectURL: blob => { downloads.push(blob); return 'blob:test'; }, revokeObjectURL() {} },
    DotNet: { invokeMethodAsync: async (...args) => { calls.push(args); return response; } },
    fetch: () => { throw Error('The calculator must not call an API'); }
  };
  vm.createContext(context);
  vm.runInContext(fs.readFileSync(path.join(root, 'app.js'), 'utf8'), context);
  const catalog = JSON.parse(fs.readFileSync(path.join(root, 'data/newer_bonds.json'), 'utf8'), (key, value) => {
    if (value && !Array.isArray(value) && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k, v]) => [k[0].toLowerCase() + k.slice(1), v]));
    return value;
  });
  context.window.valoresrd.initialize(catalog);
  return { get: id => elements.get(id), context, catalog, calls, downloads, respond: value => { response = value; } };
}

const result = {
  emisor: 'Banco Central', alias: 'DO1002247224', isin: 'DO1002247224', moneda: 'DOP', tipo: 'Certificado', metodo: 'Actual/Actual',
  fechaInicio: '2010-07-21', fechaVencimiento: '2017-07-21', fechaLiquidacion: '2010-07-22', tasaCupon: .14, diasAVencimiento: 2556,
  valorNominal: 100000, valorCompra: 119805.85, valorTransado: 119844.21, yield: .1, precioLimpio: 1.1980585711,
  precioSucio: 1.1984421328, cuponCorrido: 38.36, ratioCupon: .99457, diasAcumulados: 1, macaulayDuration: 8.996943
};
const calculation = { result, columns: ['Flujo', 'Fecha de Pago', 'Días', 'Acumulados', 'Monto', 'Valor Presente'], payments: [['1', '21-Jan-2011', '184', '184', '7,057.53', '6,723.24'], ['', 'Total', '', '', '7,057.53', '6,723.24']] };

test('catalog, issuer changes, metadata and denomination alignment', async () => {
  const ui = setup();
  assert.equal(ui.get('calculatorFields').disabled, false);
  assert.equal(ui.get('catalogCount').textContent, '235 instrumentos · catálogo BCRD');
  assert.equal(ui.get('emisorDrop').value, 'BCRD');
  ui.get('titulo').value=ui.catalog.find(entry=>entry.offeringTerms)?.id;
  await ui.get('titulo').fire('change');
  assert.equal(ui.get('valorNominalInput').min, 10000);
  assert.equal(ui.get('valorNominalInput').step, 10000);
  const selected=ui.catalog.find(entry=>entry.id === ui.get('titulo').value);
  assert.equal(ui.get('bondHeading').textContent, selected.bond.alias);
  assert.equal(ui.get('emisorDrop').value, 'BCRD');
  assert(ui.get('titulo').children.every(option => option.textContent.includes(ui.catalog.find(e=>e.id === option.value).bond.maturityDate.slice(0,4))), 'Maturity year missing from title options');
  assert.equal(ui.get('bondCurrency').textContent, 'DOP');
  assert.equal(ui.get('offeringSummary').hidden, false);
  assert(ui.get('nominalHelp').textContent.includes('1,000,000'));
  assert(ui.get('nominalHelp').textContent.includes('no límite de valoración'));
  assert.equal(ui.get('offeringName').textContent, selected.offeringTerms.emissionName);
  ui.get('emisorDrop').value = 'Hacienda';
  await ui.get('emisorDrop').fire('change');
  assert.equal(ui.get('titulo').children.length, 31);
  assert.equal(ui.get('valorNominalInput').min, 1);
  assert.equal(ui.get('valorNominalInput').step, 1);
  assert.equal(ui.get('offeringSummary').hidden, true);
  const hacienda=ui.catalog.find(entry=>entry.id === ui.get('titulo').value);
  assert.equal(ui.get('bondCurrency').textContent, hacienda.bond.alias.includes('MHUS') ? 'USD' : 'DOP');
  assert.equal(ui.get('valorNominalInput').value % ui.get('valorNominalInput').step, 0);
});

test('Hacienda names select USD for MHUS and DOP otherwise', async () => {
  const ui=setup();
  ui.get('emisorDrop').value='Hacienda';
  await ui.get('emisorDrop').fire('change');
  const seen=new Set();
  for (const entry of ui.catalog.filter(entry=>entry.issuer === 'Hacienda')) {
    ui.get('titulo').value=entry.id;
    await ui.get('titulo').fire('change');
    const expected=entry.bond.alias.includes('MHUS') ? 'USD' : 'DOP';
    seen.add(expected);
    assert.equal(ui.get('bondCurrency').textContent,expected);
    assert.equal(ui.get('nominalCurrency').textContent,expected);
    assert.equal(ui.get('offeringSummary').hidden,true);
  }
  assert.equal(seen.size,2);
});

test('confirmed USD currencies do not imply offering terms or unblock REMIX', async () => {
  const ui=setup();
  for (const issuer of ['CEPM', 'EGE ITABO', 'ENADOM', 'HAINA INVESTMENT', 'REMIX', 'CONSORCIO MACAO']) {
    ui.get('emisorDrop').value=issuer;
    await ui.get('emisorDrop').fire('change');
    const expected=issuer === 'CONSORCIO MACAO' ? 'DOP' : 'USD';
    assert.equal(ui.get('bondCurrency').textContent,expected);
    assert.equal(ui.get('offeringSummary').hidden,true);
    assert.equal(ui.get('valorNominalInput').step,1);
    assert(ui.get('nominalHelp').textContent.includes('no informa denominación mínima'));
    if (issuer === 'REMIX') assert.equal(ui.get('calcularButton').disabled,true);
  }
});

test('verified emissions show sourced currencies and principal schedules stay blocked', async () => {
  const ui=setup();
  const verified=JSON.parse(fs.readFileSync(path.join(__dirname,'../data/verified-bond-currencies.json'),'utf8'));
  for (const evidence of verified) {
    ui.get('emisorDrop').value=evidence.Issuer;
    await ui.get('emisorDrop').fire('change');
    ui.get('titulo').value=ui.catalog.find(entry=>entry.bond.iSIN === evidence.ISIN).id;
    await ui.get('titulo').fire('change');
    assert.equal(ui.get('bondCurrency').textContent,evidence.Currency);
    assert.equal(ui.get('nominalCurrency').textContent,evidence.Currency);
    assert.equal(ui.get('offeringSummary').hidden,true);
    if(evidence.RequiresPrincipalSchedule) {
      assert.equal(ui.get('calcularButton').disabled,true);
      assert(ui.get('bondNotice').textContent.includes('amortizaciones'));
    }
  }
  assert.equal(ui.catalog.filter(entry=>!entry.bond.currency).length,18);
  assert(ui.catalog.filter(entry=>!entry.bond.currency).every(entry=>entry.issuer === 'GlobalLink'));
});

test('unverified irregular schedules are visible but cannot be calculated', async () => {
  const ui=setup();
  const blocked=ui.catalog.find(entry=>entry.unsupportedReason);
  ui.get('emisorDrop').value=blocked.issuer;
  await ui.get('emisorDrop').fire('change');
  ui.get('titulo').value=blocked.id;
  await ui.get('titulo').fire('change');
  assert.equal(ui.get('calcularButton').disabled,true);
  assert.equal(ui.get('bondNotice').textContent,blocked.unsupportedReason);
  await ui.get('calculationForm').fire('submit');
  assert.equal(ui.calls.length,0);
});

test('three modes call the C# bridge, render results, and discard stale valuations', async () => {
  const ui = setup();
  ui.respond(calculation);
  for (const [index, name] of ['tasa', 'precio_limpio', 'valor_transado'].entries()) {
    for (const other of ['tasa', 'precio_limpio', 'valor_transado']) ui.get(other + 'Radio').checked = other === name;
    await ui.get(name + 'Radio').fire('change');
    assert.equal(ui.get(name + 'Input').disabled, false);
    await ui.get('calculationForm').fire('submit');
    const [assembly, method, payload] = ui.calls.at(-1);
    assert.equal(assembly, 'ValoresRD'); assert.equal(method, 'Calculate');
    assert.equal(payload.mode, index + 1);
    assert.equal(payload.value, Number(ui.get(name + 'Input').value));
    assert.equal(payload.nominal, Number(ui.get('valorNominalInput').value));
    assert.equal(payload.id, ui.get('titulo').value);
    assert.equal(ui.get('ResultsContent').hidden, false);
    assert.equal(ui.get('tableContent').hidden, false);
    assert.equal(ui.get('keyMetrics').children.length, 3);
    assert.equal(ui.get('paymentCount').textContent, '1 pago pendiente a partir de la liquidación');
    await ui.get('calculationForm').fire('input');
    assert.equal(ui.get('ResultsContent').hidden, true);
    assert.equal(ui.get('emptyState').hidden, false);
  }
});

test('validation, calculation errors and runtime failure remain recoverable', async () => {
  const ui = setup();
  ui.get('calculationForm').valid = false;
  await ui.get('calculationForm').fire('submit');
  assert.equal(ui.calls.length, 0);
  ui.get('calculationForm').valid = true;
  ui.respond({ error: 'Fecha inválida' });
  await ui.get('calculationForm').fire('submit');
  assert.equal(ui.get('status').textContent, 'Fecha inválida');
  assert.equal(ui.get('calculatorFields').disabled, false);
  assert.equal(ui.get('loaderDiv').hidden, true);
  ui.context.window.valoresrd.fail('Sin conexión');
  assert.equal(ui.get('status').textContent, 'Sin conexión');
  assert.equal(ui.get('calculatorFields').disabled, true);
});

test('CSV preserves formatted amounts and about dialog opens and closes', async () => {
  const ui = setup();
  ui.respond(calculation);
  await ui.get('calculationForm').fire('submit');
  await ui.get('exportPayments').fire('click');
  const csv = await ui.downloads[0].text();
  assert(csv.includes('"7,057.53"'));
  assert(csv.includes('"Fecha de Pago"'));
  await ui.get('aboutButton').fire('click'); assert.equal(ui.get('aboutDialog').open, true);
  await ui.get('closeAbout').fire('click'); assert.equal(ui.get('aboutDialog').open, false);
});
