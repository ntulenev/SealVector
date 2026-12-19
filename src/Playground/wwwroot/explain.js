import { $, api, node } from './ui.js'

const precision = value => value.toFixed(5)

function plot(label, vector, limit, color) {
  const panel = node('div', null, 'series')
  const canvas = node('canvas')
  canvas.setAttribute('aria-hidden', 'true')
  canvas.width = 1200
  canvas.height = 164
  const pen = canvas.getContext('2d')
  const mid = canvas.height / 2
  pen.fillStyle = '#354753'
  pen.fillRect(0, mid, canvas.width, 1)
  pen.fillStyle = color
  const step = canvas.width / vector.length
  vector.forEach((value,i) => {
    pen.fillRect(i * step, mid, Math.max(1, step * 0.75), -value * mid / limit)
  })
  const marker = node('i')
  const heading = node('div')
  const value = node('strong')
  heading.append(node('span', label), value)
  panel.append(heading, canvas, marker)
  function select(index) {
    value.textContent = precision(vector[index])
    marker.style.left = 100 * (index + 0.5) / vector.length + '%'
  }
  return {panel, select}
}

function calculation(row, coordinates, context) {
  const {metric, response, query} = context
  const a = response.explanation.query, b = coordinates
  const dot = (x,y) => x.reduce((sum,value,i) => sum + value * y[i], 0)
  const product = dot(a,b)
  const norms = Math.sqrt(dot(a,a) * dot(b,b))
  const squared = a.reduce((sum,value,i) => sum + (value - b[i]) ** 2, 0)
  const score = [product / norms, product, Math.sqrt(squared)][metric]
  if (a.length !== b.length || !Number.isFinite(score) || Math.abs(score - row.score) > 1e-5 * Math.max(1,Math.abs(score))) {
    throw new Error('The stored vector changed. Search again to refresh the score.')
  }
  const box = node('section', null, 'math')
  const formula = ['Cosine similarity', 'Dot product', 'Euclidean distance'][metric]
  const expression = [precision(product) + ' ÷ ' + precision(norms),
    'Σ (qᵢ × xᵢ)', '√' + precision(squared)][metric]
  const summary = node('div', null, 'formula')
  summary.append(node('div', formula), node('strong', precision(row.score)), node('span', expression))
  const limit = Math.max(...a.map(Math.abs), ...b.map(Math.abs)) || 1
  const left = plot('Query · ' + (query.startsWith('[') ? 'Supplied vector' : query), a, limit, '#56e3d1')
  const right = plot('Record · ' + row.text, b, limit, '#9cbaff')
  const slider = node('input')
  slider.type = 'range'
  slider.min = 1
  slider.max = a.length
  slider.value = 1
  slider.setAttribute('aria-label','Dimension')
  const readout = node('output')
  slider.oninput = () => {
    const i = Number(slider.value) - 1
    left.select(i)
    right.select(i)
    const contribution = metric === 2 ? (a[i] - b[i]) ** 2 : a[i] * b[i]
    readout.textContent = 'Dimension ' + slider.value + ' / ' + a.length + '  ·  ' +
      (metric === 2 ? 'Squared difference ' : 'Product ') + precision(contribution)
  }
  slider.oninput()
  box.append(summary, left.panel, right.panel, slider, readout)
  box.append(node('p', [
    'Sum all products and divide by the product of the two vector lengths.',
    'Sum the coordinate products across all dimensions.',
    'Sum the squared differences and take the square root. Smaller distances rank first.'
  ][metric]))
  if (row.hybrid) box.append(node('p','Hybrid score · (' + precision(row.hybrid.vector) + ' vector + ' +
    precision(row.hybrid.lexical) + ' label) ÷ 2 = ' + precision(row.hybrid.combined)))
  return box
}

function neighborhood(map, row, context) {
  const chart = node('div', null, 'chart')
  const points = [...map.points, map.query]
  const scale = key => {
    const values = points.map(p => p[key])
    const min = Math.min(...values), span = Math.max(...values) - min
    return value => span ? 10 + 80 * (value - min) / span : 50
  }
  const x = scale('x'), y = scale('y')
  const names = new Map(context.records.map(r => [r.id, r.text]))
  const ids = new Set(context.response.hits.map(r => r.id))
  for (const point of points) {
    const query = point === map.query
    const dot = node('span', null, 'dot')
    dot.title = query ? 'Query' : names.get(point.id) || point.id
    dot.classList.toggle('near', !query && ids.has(point.id))
    dot.classList.toggle('picked', !query && point.id === row.id)
    dot.classList.toggle('origin', query)
    dot.style.left = x(point.x) + '%'
    dot.style.bottom = y(point.y) + '%'
    chart.append(dot)
  }
  return chart
}

export async function explain(row, context) {
  const dialog = $('#explanation'), root = $('#breakdown')
  const {response, path, space, source} = context
  const {vectorMs, hybridMs, query} = response.explanation
  const summary = node('p', source + '  ·  ' + space.model + '  ·  ' + query.length + 'D  ·  ' +
    response.tokens + ' tokens', 'model-line')
  const work = node('div', null, 'work')
  const side = node('section', null, 'neighborhood')
  const timings = node('dl')
  for (const [label, ms] of [['Embedding',response.embeddingMs],['Vector search',vectorMs],['Hybrid ranking',hybridMs]]) {
    const line = node('div')
    line.append(node('dt',label),node('dd',ms.toFixed(3) + ' ms'))
    timings.append(line)
  }
  side.append(node('h3','Query neighborhood'),timings)
  root.replaceChildren(summary,work)
  dialog.showModal()
  work.append(node('p','Loading coordinates…'))
  try {
    const record = await api(path + '/record?id=' + encodeURIComponent(row.id))
    work.replaceChildren(calculation(row, record.vector, context),side)
    const map = await api(path + '/projection','POST',query)
    const legend = node('div', null, 'legend')
    for (const text of ['Query','Selected','Results']) legend.append(node('span',text))
    timings.before(neighborhood(map,row,context),legend,
      node('p','PCA includes the query. The full vector determines the raw score.'))
  } catch (error) {
    if (work.contains(side)) side.append(node('p',error.message))
    else work.replaceChildren(node('p',error.message))
  }
}
