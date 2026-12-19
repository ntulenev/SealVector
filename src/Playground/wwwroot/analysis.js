import { $, api, node, showError } from './ui.js'

export async function explore(base, records, info, focusId, signal) {
  let selection
  const panel = $('#explorer')
  panel.replaceChildren(node('p','Calculating projection…'))
  if (!records.length) { panel.replaceChildren(node('p','Import records in Collections first.')); return }
  const points = await api(base + '/projection', 'GET', undefined, signal)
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
    selection?.abort()
    selection = new AbortController()
    const active = AbortSignal.any([signal, selection.signal])
    for (const [key,btn] of buttons) btn.classList.toggle('active',key === id)
    picker.value = id
    inspector.replaceChildren(node('h2','Original space'),picker)
    const row = await api(base + '/record?id=' + encodeURIComponent(id), 'GET', undefined, active)
    const result = await api(base + '/search','POST',{vector:row.vector,topK:6}, active)
    active.throwIfAborted()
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
