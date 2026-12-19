import { $, api, node, showError } from './ui.js'

let generation = 0
const defaultIndex = 'Packed · Int8'
const percent = value => (value * 100).toFixed(1) + '%'
const number = value => value.toLocaleString('en-US')
const latency = value => value.toFixed(2) + ' µs'
const size = value => value < 1024 ? number(value) + ' B' : (value / 1024).toFixed(2) + ' KiB'

function measure(label, key, format, flat, strategy) {
  const block = node('div',null,'measure')
  block.append(node('h3',label))
  const max = key === 'recall' ? 1 : Math.max(flat[key],strategy[key])
  for (const [index,row] of [flat,strategy].entries()) {
    const line = node('div')
    const bar = node('span',null,'track')
    const fill = node('span')
    fill.style.width = (max ? row[key] / max * 100 : 0) + '%'
    bar.append(fill)
    line.append(node('span',index ? 'B' : 'A'),bar,node('strong',format(row[key])))
    block.append(line)
  }
  return block
}

function compareFlat(rows, chosen, drawRows) {
  const area = node('div',null,'comparison')
  const controls = node('div',null,'compare-controls')
  const picker = node('select')
  picker.setAttribute('aria-label','Compare with Flat')
  const flat = rows.find(row => row.variant === 'Flat')
  for (const row of rows) {
    if (row !== flat) picker.add(new Option(row.variant,row.variant))
  }
  picker.value = chosen
  const chart = node('div',null,'measures')
  chart.setAttribute('aria-live','polite')
  const update = () => {
    const strategy = rows.find(row => row.variant === picker.value)
    chart.replaceChildren(
      measure('Recall at 5','recall',percent,flat,strategy),
      measure('p95 latency','p95Us',latency,flat,strategy),
      measure('Vector payload','payloadBytes',size,flat,strategy))
    drawRows(strategy)
  }
  controls.append(node('strong','A   Flat'),node('span','vs'),node('strong','B'),picker)
  picker.onchange = update
  area.append(controls,chart)
  update()
  return area
}

export async function compare(base, records, signal, choice = defaultIndex, order = 'original') {
  const request = ++generation
  const panel = $('#benchmarks')
  panel.replaceChildren(node('p','Comparing local indexes…','empty'))
  if (!records.length) { panel.replaceChildren(node('p','Import records in Collections first.','empty')); return }
  const rows = await api(base + '/benchmarks', 'GET', undefined, signal)
  if (request !== generation || panel.hidden) return
  const run = node('button','Run again')
  const heading = node('div',null,'summary')
  const sort = node('select')
  sort.setAttribute('aria-label','Sort strategies')
  for (const [key,label] of Object.entries({original:'Index family',recall:'Highest recall',p95Us:'Lowest p95',
    payloadBytes:'Smallest payload',buildAllocated:'Least allocated'})) sort.add(new Option(label,key))
  sort.value = order
  heading.append(node('h2','Index comparison'),sort,run)
  const table = node('table')
  const header = node('tr')
  for (const label of ['Strategy','Recall','p50 (µs)','p95 (µs)','Build (ms)','Vectors (B)','Allocated (B)'])
    header.append(node('th',label))
  function drawRows(strategy) {
    choice = strategy.variant
    const sorted = rows.slice()
    if (sort.value !== 'original') {
      const key = sort.value
      sorted.sort((a,b) => (key === 'recall' ? -1 : 1) * (a[key] - b[key]))
    }
    table.replaceChildren(header)
    for (const row of sorted) {
      const line = node('tr')
      if (row === strategy) line.className = 'compared'
      for (const value of [row.variant,percent(row.recall),row.p50Us.toFixed(2),row.p95Us.toFixed(2),
        row.buildMs.toFixed(2),number(row.payloadBytes),number(row.buildAllocated)]) line.append(node('td',value))
      const recall = node('progress')
      recall.value = row.recall
      recall.setAttribute('aria-hidden','true')
      line.children[1].prepend(recall)
      table.append(line)
    }
  }
  const comparison = compareFlat(rows,choice,drawRows)
  if (!rows.some(row => row.variant === 'Packed · Half')) {
    comparison.append(node('p','Half precision unavailable for these vectors. Try Float32 or Int8.','caption'))
  }
  sort.onchange = () => drawRows(rows.find(row => row.variant === choice))
  run.onclick = () => compare(base,records,signal,choice,sort.value).catch(showError)
  const scroll = node('div',null,'scroll')
  scroll.append(table)
  panel.replaceChildren(heading,comparison,scroll,node('p','Queries use the first ' + Math.min(records.length,32) +
    ' stored vectors, including self matches. Five passes after warmup. HNSW parameters are M / construction width / search width. ' +
    'Churn deletes and reinserts every fifth row. Allocations cover the build or update. Vector payload excludes index overhead.','caption'))
}
