import {api,node,showError} from './ui.js'
const $ = s => document.querySelector(s)
let selected = 0

export async function explore(base, records, info, focusId) {
  const panel = $('#explorer')
  panel.replaceChildren(node('p','Calculating projection…'))
  if (!records.length) { panel.replaceChildren(node('p','Import records in Collections first.')); return }
  const points = await api(base + '/projection')
  const rows = new Map(records.map(row => [row.id,row]))
  const chart = node('div',null,'chart')
  const inspector = node('div',null,'panel inspector')
  const left = node('div',null,'panel plot')
  left.append(node('h2','Principal components'),node('p',info.name + ' · ' + points.length + ' records · 2D'),chart,
    node('p','Projection distorts distances. Rankings use all ' + info.spec.space.dimensions + ' dimensions.'))
  panel.replaceChildren(left,inspector)
  const scale = key => {
    const values = points.map(p => p[key])
    const min = Math.min(...values)
    const range = Math.max(...values) - min
    return n => range ? 9 + 82 * (n - min) / range : 50
  }
  const x = scale('x'), y = scale('y')
  const buttons = new Map()
  const picker = node('select')
  picker.setAttribute('aria-label','Focus record')
  async function focus(id) {
    const sequence = ++selected
    for (const [key,btn] of buttons) btn.classList.toggle('active',key === id)
    picker.value = id
    inspector.replaceChildren(node('h2','Original space'),picker)
    const row = await api(base + '/record?id=' + encodeURIComponent(id))
    const result = await api(base + '/search','POST',{vector:row.vector,topK:6})
    if (sequence !== selected) return
    const hits = result.hits.filter(hit => hit.id !== id).slice(0,5)
    inspector.append(node('p',['Cosine similarity','Dot product','Euclidean distance'][info.spec.metric]))
    for (const hit of hits) {
      buttons.get(hit.id)?.classList.add('near')
      const button = node('button',null,'entry')
      button.append(node('span',hit.text),node('span',hit.score.toFixed(4),'rank'))
      button.onclick = () => select(hit.id)
      inspector.append(button)
    }
  }
  function select(id) {
    for (const btn of buttons.values()) btn.classList.remove('near')
    focus(id).catch(showError)
  }
  for (const point of points) {
    const label = rows.get(point.id)?.text || point.id
    const dot = node('button',null,'dot')
    dot.title = label
    dot.setAttribute('aria-label',label)
    dot.style.left = x(point.x) + '%'
    dot.style.bottom = y(point.y) + '%'
    dot.onclick = () => select(point.id)
    chart.append(dot)
    buttons.set(point.id,dot)
    picker.add(new Option(label,point.id))
  }
  picker.onchange = () => select(picker.value)
  await focus(buttons.has(focusId) ? focusId : points[0].id)
}
export async function compare(base, records) {
  const panel = $('#benchmarks')
  const run = node('button','Run again')
  run.onclick = () => compare(base,records).catch(showError)
  const heading = node('div',null,'summary')
  heading.append(node('h2','Recall against Flat · K = 5'),run)
  panel.replaceChildren(node('p','Comparing local indexes…','empty'))
  if (!records.length) { panel.replaceChildren(node('p','Import records in Collections first.','empty')); return }
  const rows = await api(base + '/benchmarks')
  const table = node('table')
  const header = node('tr')
  for (const label of ['Strategy','Recall','p50 (µs)','p95 (µs)','Build (ms)','Vectors (B)','Allocated (B)'])
    header.append(node('th',label))
  table.append(header)
  for (const row of rows) {
    const line = node('tr')
    for (const value of [row.variant,(100*row.recall).toFixed(1)+'%',row.p50Us.toFixed(2),row.p95Us.toFixed(2),
      row.buildMs.toFixed(2),row.payloadBytes.toLocaleString('en-US'),row.buildAllocated.toLocaleString('en-US')])
      line.append(node('td',value))
    const recall = node('progress')
    recall.value = row.recall
    recall.setAttribute('aria-hidden', 'true')
    line.children[1].prepend(recall)
    table.append(line)
  }
  const scroll = node('div',null,'scroll')
  scroll.append(table)
  panel.replaceChildren(heading,scroll,node('p','Queries use the first ' + Math.min(records.length,32) +
    ' stored vectors, including self matches. Five passes after warmup. HNSW parameters are M / construction width / search width. ' +
    'Churn deletes and reinserts every fifth row. Allocations cover the build or update, not retained memory.','caption'))
}
