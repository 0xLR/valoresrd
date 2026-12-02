const $ = id => document.getElementById(id);
const modes = ['tasa', 'precio_limpio', 'valor_transado'];
const number = (value, digits = 2) => new Intl.NumberFormat('es-DO', { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(value);
const date = value => new Date(value).toLocaleDateString('es-DO', { day: '2-digit', month: 'short', year: 'numeric', timeZone: 'UTC' });
let catalog = [];
let lastCalculation = null;
let busy = false;

function todayISO() {
  const today = new Date();
  return `${today.getFullYear()}-${String(today.getMonth()+1).padStart(2,'0')}-${String(today.getDate()).padStart(2,'0')}`;
}

function selectedEntry() {
  return catalog.find(entry => entry.id === $('titulo').value);
}

function clearResults() {
  lastCalculation = null;
  $('ResultsContent').hidden = true;
  $('tableContent').hidden = true;
  $('emptyState').hidden = false;
  $('status').textContent = '';
}

function selectBond() {
  const { bond, issuer, methodology, unsupportedReason, offeringTerms, currencySourceUrl } = selectedEntry();
  const nominal = $('valorNominalInput');
  nominal.min = nominal.step = bond.denomination;
  nominal.value = Math.ceil(Math.max(Number(nominal.value) || 100000, bond.denomination) / bond.denomination) * bond.denomination;
  const start = new Date(bond.issueDate), end = new Date(bond.maturityDate);
  start.setUTCDate(start.getUTCDate() + 1);
  end.setUTCDate(end.getUTCDate() - 1);
  const settlement = $('fechaPicker');
  settlement.min = start.toISOString().slice(0, 10);
  settlement.max = end.toISOString().slice(0, 10);
  settlement.value = todayISO();
  if (settlement.value < settlement.min) settlement.value = settlement.min;
  if (settlement.value > settlement.max) settlement.value = settlement.max;
  $('nominalCurrency').textContent = bond.currency || 'u.m.';
  $('nominalHelp').textContent = offeringTerms
    ? `Valor unitario: ${number(bond.denomination, 0)} ${bond.currency}. Mínimo de la oferta: ${number(offeringTerms.minimumInvestment, 0)} ${bond.currency} (referencia, no límite de valoración).`
    : methodology
    ? `Importe en ${bond.currency || 'unidades monetarias'}. La fuente no informa denominación mínima.`
    : `Mínimo ${number(bond.denomination, 0)} ${bond.currency}, en múltiplos de ${number(bond.denomination, 0)}.`;
  $('dateHelp').textContent = `Del ${date(settlement.min)} al ${date(settlement.max)}.`;
  $('bondIssuer').textContent = issuer;
  $('bondCurrency').textContent = bond.currency || 'Moneda no informada';
  $('bondHeading').textContent = bond.alias;
  $('bondDescription').textContent = `${methodology || bond.type} · ISIN ${bond.isin}`;
  $('bondNotice').textContent = unsupportedReason || (offeringTerms
    ? `Moneda y datos de oferta según la tabla facilitada. ${offeringTerms.rateType === 'TASA FIJA' ? 'Tasa fija. ' : ''}No se aportó un calendario de amortizaciones: se supone capital íntegro al vencimiento.`
    : `${bond.currency ? `Moneda ${bond.currency} según ${currencySourceUrl ? 'documentación consultada' : 'confirmación facilitada'}. El catálogo no incluye denominación ni calendario de amortizaciones.` : 'La fuente no informa moneda, denominación ni amortizaciones.'} Se suponen cupón constante y capital íntegro al vencimiento.`);
  $('offeringSummary').hidden = !offeringTerms;
  if (offeringTerms) {
    $('offeringName').textContent = offeringTerms.emissionName;
    $('offeringMinimum').textContent = `${number(offeringTerms.minimumInvestment)} ${bond.currency}`;
    $('offeringAudience').textContent = offeringTerms.audience;
    $('offeringTotal').textContent = `${number(offeringTerms.totalAmount)} ${bond.currency}`;
  }
  $('calcularButton').disabled = Boolean(unsupportedReason);
  $('bondCoupon').textContent = `${number(bond.couponRate, 3).replace(/0+$/, '').replace(/[.,]$/, '')}%`;
  $('bondIssue').textContent = date(bond.issueDate);
  $('bondMaturity').textContent = date(bond.maturityDate);
  $('bondFrequency').textContent = bond.frequency;
  clearResults();
}

function selectIssuer() {
  $('titulo').replaceChildren();
  for (const entry of catalog.filter(entry => entry.issuer === $('emisorDrop').value)) {
    const option = document.createElement('option');
    option.value = entry.id;
    option.textContent = `${entry.bond.alias} · ${date(entry.bond.maturityDate)} · ${number(entry.bond.couponRate, 2)}%`;
    if (catalog.filter(other => other.bond.isin === entry.bond.isin).length > 1) option.textContent += ` · #${entry.sourceId}`;
    $('titulo').append(option);
  }
  const today = todayISO();
  const current = catalog.find(entry => entry.issuer === $('emisorDrop').value && !entry.unsupportedReason && entry.bond.maturityDate.slice(0,10) > today);
  if (current) $('titulo').value = current.id;
  selectBond();
}

function selectMode() {
  for (const name of modes) {
    const input = $(name + 'Input');
    input.disabled = !$(name + 'Radio').checked;
    input.required = !input.disabled;
  }
}

function table(id, rows, header) {
  const element = document.createElement('table');
  element.id = id;
  const caption = element.createCaption();
  caption.className = 'sr-only';
  caption.textContent = header ? 'Calendario de pagos y valor presente de los flujos' : 'Detalle completo de la valoración';
  if (header) {
    const tr = element.createTHead().insertRow();
    for (const value of header) {
      const th = document.createElement('th');
      th.scope = 'col';
      th.textContent = value;
      tr.append(th);
    }
  }
  const tbody = element.createTBody();
  for (const row of rows) {
    const tr = tbody.insertRow();
    if (header && row[1] === 'Total') tr.className = 'total-row';
    row.forEach((value, index) => {
      const cell = document.createElement(!header && index === 0 ? 'th' : 'td');
      cell.textContent = value;
      if (!header && index === 0) { cell.className = 'propertyLabel'; cell.scope = 'row'; }
      tr.append(cell);
    });
  }
  return element;
}

function renderMetrics(result) {
  $('keyMetrics').replaceChildren();
  for (const [label, value, unit] of [
    ['Precio limpio', number(result.precioLimpio * 100, 4), '%'],
    ['Rendimiento anual', number(result.yield * 100, 4), '%'],
    ['Valor transado', number(result.valorTransado), result.moneda]
  ]) {
    const group = document.createElement('div'), term = document.createElement('dt'), amount = document.createElement('dd'), suffix = document.createElement('small');
    term.textContent = label;
    amount.textContent = value;
    suffix.textContent = unit;
    amount.append(suffix);
    group.append(term, amount);
    $('keyMetrics').append(group);
  }
}

function renderResults(data) {
  const r = data.result;
  const rows = [
    ['Emisor', r.emisor], ['Título', r.alias], ['Fecha de emisión', date(r.fechaInicio)], ['Fecha de vencimiento', date(r.fechaVencimiento)],
    ['Código ISIN', r.isin], ['Moneda', r.moneda], ['Tipo', r.tipo], ['Base de cálculo', r.metodo], ['Tasa cupón', number(r.tasaCupon * 100, 4) + '%'],
    ['Días a vencimiento', number(r.diasAVencimiento, 0)], ['Valor nominal', number(r.valorNominal)], ['Valor de compra', number(r.valorCompra)],
    ['Valor transado', number(r.valorTransado)], ['Rendimiento anual', number(r.yield * 100, 8) + '%'], ['Precio limpio', number(r.precioLimpio * 100, 8) + '%'],
    ['Precio sucio', number(r.precioSucio * 100, 8) + '%'], ['Cupón corrido', number(r.cuponCorrido)], ['Fecha de valoración', date(r.fechaLiquidacion)],
    ['Ratio cupón', number(r.ratioCupon, 5)], ['Días acumulados', number(r.diasAcumulados, 0)], [r.usesCatalogMethod ? 'Duración Macaulay (años)' : 'Duración (motor histórico)', number(r.macaulayDuration, 6)]
  ];
  renderMetrics(r);
  $('valuationDate').textContent = `Liquidación al ${date(r.fechaLiquidacion)} · Nominal ${number(r.valorNominal)} ${r.moneda}`;
  $('ResultsDiv').replaceChildren(table('ResultsTable', rows));
  $('TableDiv').replaceChildren(table('tableOfPayments', data.payments, data.columns));
  const count = data.payments.filter(row => row[1] !== 'Total').length;
  $('paymentCount').textContent = `${count} ${count === 1 ? 'pago pendiente' : 'pagos pendientes'} a partir de la liquidación`;
  $('paymentCurrency').textContent = r.moneda;
  $('ResultsContent').hidden = $('tableContent').hidden = false;
  $('emptyState').hidden = true;
  $('status').textContent = 'Valoración calculada.';
  $('status').classList.add('success');
  if (window.matchMedia('(max-width: 800px)').matches) scrollToSection('ResultsSection');
}

function scrollToSection(id) {
  $(id).scrollIntoView({ behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth', block: 'start' });
}

$('emisorDrop').addEventListener('change', selectIssuer);
$('titulo').addEventListener('change', selectBond);
for (const name of modes) $(name + 'Radio').addEventListener('change', selectMode);
$('calculationForm').addEventListener('input', () => { if (!busy) clearResults(); });
selectMode();

$('calculationForm').addEventListener('submit', async event => {
  event.preventDefault();
  if (busy || !catalog.length || !$('calculationForm').reportValidity()) return;
  if (selectedEntry().unsupportedReason) { $('status').textContent = selectedEntry().unsupportedReason; return; }
  const mode = modes.findIndex(name => $(name + 'Radio').checked) + 1;
  const request = { id: $('titulo').value, settlement: $('fechaPicker').value, nominal: Number($('valorNominalInput').value), mode, value: Number($(modes[mode - 1] + 'Input').value) };
  busy = true;
  clearResults();
  $('status').classList.remove('success');
  $('calculatorFields').disabled = true;
  $('calculateLabel').textContent = 'Calculando…';
  $('loaderDiv').hidden = false;
  $('emptyState').hidden = true;
  try {
    // Paint progress before entering the synchronous legacy calculator.
    await new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve, 0)));
    const data = await DotNet.invokeMethodAsync('ValoresRD', 'Calculate', request);
    if (data.error) throw Error(data.error);
    lastCalculation = data;
    renderResults(data);
  } catch (error) {
    $('status').textContent = error.message || 'No se pudo completar la valoración.';
    $('emptyState').hidden = false;
  } finally {
    busy = false;
    $('calculatorFields').disabled = false;
    $('loaderDiv').hidden = true;
    $('calculateLabel').textContent = 'Calcular valoración';
  }
});

$('pagosButton').addEventListener('click', () => scrollToSection('tableSection'));
$('exportPayments').addEventListener('click', () => {
  if (!lastCalculation) return;
  const rows = [lastCalculation.columns, ...lastCalculation.payments];
  const csv = '\uFEFF' + rows.map(row => row.map(value => '"' + String(value ?? '').replaceAll('"', '""') + '"').join(',')).join('\r\n');
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = `flujos-${lastCalculation.result.isin}-${$('fechaPicker').value}.csv`;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
});
$('aboutButton').addEventListener('click', () => $('aboutDialog').showModal());
$('closeAbout').addEventListener('click', () => $('aboutDialog').close());
$('aboutDialog').addEventListener('click', event => { if (event.target === $('aboutDialog')) { const rect = event.target.getBoundingClientRect(); if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) event.target.close(); } });

window.valoresrd = {
  initialize(data) {
    if (!Array.isArray(data) || !data.length) return this.fail('No hay instrumentos disponibles en el catálogo.');
    catalog = data;
    $('emisorDrop').replaceChildren();
    for (const issuer of [...new Set(data.map(entry => entry.issuer))]) {
      const option = document.createElement('option');
      option.value = issuer;
      option.textContent = ({ BCRD: 'Banco Central', Hacienda: 'Ministerio de Hacienda' })[issuer] || issuer;
      $('emisorDrop').append(option);
    }
    if (data.some(entry => entry.issuer === 'BCRD')) $('emisorDrop').value = 'BCRD';
    selectIssuer();
    $('calculatorFields').disabled = false;
    $('catalogCount').textContent = `${data.length} instrumentos · catálogo BCRD`;
  },
  fail(message) {
    $('wasm-app').textContent = '';
    $('status').textContent = message;
    $('calculatorFields').disabled = true;
    $('catalogCount').textContent = 'Catálogo no disponible';
  }
};
