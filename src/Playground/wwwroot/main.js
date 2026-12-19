import { parseCsv } from './csv.js'

const $ = selector => document.querySelector(selector)
export function node(tag, content, className) {
  const item = document.createElement(tag)
  if (content != null) item.textContent = content
  if (className) item.className = className
  return item
}
const collection = $('#collection')
let catalog, records, revision = 0
import {explore,compare} from './analysis.js'
const views = {explorer:explore,benchmarks:compare}
export async function api(path, method = 'GET', body) {
  const response = await fetch('/api/' + path, { method, headers: {'Content-Type':'application/json'},
    body: JSON.stringify(body) })
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}))
    throw new Error(problem.detail || problem.title || 'Request failed. Check the input format.')
  }
  return response.status === 204 ? null : response.json()
}
export function showError(error) {
  const alert = $('[role=alert]')
  alert.hidden = !error
  alert.textContent = error?.message || ''
}
function action(element, fn) {
  $(element).onsubmit = async event => {
    event.preventDefault()
    showError()
    try { await fn(event.target) } catch (error) { showError(error) }
  }
}
function kit(row) {
  const item = node('span', null, 'kit')
  const color = row.id.startsWith('mun') ? '#ce3847' : row.id === 'man' ? '#872336'
    : ['#37466d','#309abb','#0e8b75','#cb7922','#6e58ac'][row.text.length % 5]
  item.innerHTML = department() === 'championships'
    ? '<svg viewBox="0 0 40 40"><path fill="#d59824" d="M9 4h22v10q0 10-9 12v6h6v4H12v-4h6v-6Q9 23 9 14Z"/><path stroke="#d59824" fill="none" stroke-width="3" d="M10 8H3Q3 19 13 19M30 8h7q0 11-10 11"/></svg>'
    : '<svg viewBox="0 0 44 44" aria-hidden="true"><path fill="'+color+'" d="M15 4q7 6 14 0L42 11l-5 11-5-3v21H12V19l-5 3-5-11Z"/><path fill="#0002" d="m12 13 3 6v21h-3zm20 0-3 6v21h3z"/><path fill="none" stroke="#fff" stroke-width="2" d="M15 4q7 12 14 0M3 19l5-3M41 19l-5-3"/><path fill="#ffdb8d" d="M24 13h5v4l-2.5 2-2.5-2Z"/></svg>'
  return item
}
function department() { return collection.value }
function base() { return 'collections/' + department() }
function info() { return catalog.find(c => c.name === department()) }
function filters() {
  return Object.fromEntries([...$('#filters').querySelectorAll('select')].filter(s => s.value).map(s => [s.name, s.value]))
}
function inspect(row, button, query) {
  document.querySelectorAll('.hit').forEach(el => el.classList.toggle('active', el === button))
  const preview = node('div', null, 'preview')
  const title = node('div')
  const id = node('div', 'ID  ' + row.id)
  id.id = 'identifier'
  title.append(node('h3', row.text), id)
  preview.append(kit(row), title)
  const list = node('dl')
  for (const [key, value] of Object.entries(row.metadata).sort()) {
    const field = node('div')
    field.append(node('dt', key),node('dd',value))
    list.append(field)
  }
  const details = $('#details')
  details.replaceChildren(node('span','Record details','eyebrow'),preview,list)
  if (department() === 'teams' && query.toLowerCase() === 'man utd') {
    const required = {sport:'Football',country:'England',gender:'Men',age:'Senior'}
    const conflicts = Object.keys(required).filter(key => row.metadata[key] !== required[key])
    const match = row.id === 'mun' && row.text === 'Manchester United' && !conflicts.length
    const note = node('div',null,match ? 'note' : 'note warn')
    note.append(node('strong',match ? '✓  Confirmed alias' : conflicts.length ? 'Keep separate' : 'Review required'),
      node('p',match ? '“Man Utd” is a known alias. Sport, country, gender and age group all match.'
        : conflicts.length ? 'Missing or conflicting attributes: ' + conflicts.join(', ') + '.'
        : 'Matching attributes alone cannot confirm this club.'))
    details.append(note)
  }
}
async function search(vector) {
  const version = ++revision
  const text = $('#text').value.trim()
  const topK = Number($('#k').value)
  const filter = filters()
  $('#rows').replaceChildren()
  $('#details').hidden = true
  $('#timing').textContent = ''
  $('#count').textContent = 'Searching…'
  try {
    const response = await api(base() + '/search','POST',{...(vector ? {vector} : {text}),topK,filter})
    if (version !== revision) return
    const {hits,embeddingMs,searchMs,tokens} = response
    $('#count').textContent = hits.length + ' of ' + records.length + ' records'
    $('#timing').replaceChildren(node('span','Embedding  ' + embeddingMs.toFixed(2) + ' ms'),
      node('span','Search  ' + searchMs.toFixed(3) + ' ms'),node('span',tokens + ' tokens'))
    if (!hits.length) $('#rows').append(node('p','No matching records.','empty'))
    const metric = info().spec.metric
    $('#score').textContent = ['Similarity','Dot product','Distance'][metric]
    for (const [index,row] of hits.entries()) {
      const button = node('button', null, 'column hit')
      const name = node('span',null,'name')
      name.append(kit(row),node('span',row.text))
      const value = node('span',null,'value')
      const bar = node('progress')
      bar.value = metric === 2 ? 1/(1+row.score) : metric === 1 ? 0.5 + Math.atan(row.score)/Math.PI : Math.max(0,row.score)
      value.append(bar,node('span',row.score.toFixed(5)))
      button.append(node('span',String(index+1).padStart(2,'0'),'rank'),name,value)
      button.onclick = () => inspect(row,button,text)
      $('#rows').append(button)
    }
    if (hits.length) {
      $('#details').hidden = false
      $('.hit').click()
    }
  } catch (error) {
    if (version !== revision) return
    $('#count').textContent = 'No results'
    showError(error)
  }
}
function showRecords() {
  $('#current').textContent = department() + ' · ' + records.length + ' records'
  $('#settings').textContent = $('#spec').textContent + ' · ' + $('#metric').textContent
  $('#records').replaceChildren()
  for (const row of records) {
    const entry = node('div',null,'entry')
    const remove = node('button','Delete')
    remove.onclick = async () => {
      if (!confirm('Delete ' + row.text + '?')) return
      try {
        await api(base() + '/record?id=' + encodeURIComponent(row.id),'DELETE')
        await refresh(department())
      } catch (error) { showError(error) }
    }
    entry.append(node('span',row.id + ' · ' + row.text),remove)
    $('#records').append(entry)
  }
}
async function refresh(name = 'teams') {
  catalog = await api('collections')
  collection.replaceChildren(...catalog.map(c => new Option(c.name,c.name)))
  if (catalog.some(c => c.name === name)) collection.value = name
  await navigate(true)
}
async function navigate(reset = false) {
  const version = ++revision
  window.scrollTo(0,0)
  showError()
  const page = location.hash.slice(1) || 'search'
  document.querySelectorAll('main>section').forEach(s => s.hidden = s.id !== page)
  document.querySelectorAll('nav a').forEach(a => {
    const active = a.hash === '#' + page
    a.classList.toggle('active',active)
    if (active) $('h1').textContent = page === 'search' ? 'Search playground' : a.textContent
  })
  if (!info()) {
    if (page !== 'collections') location.hash = 'collections'
    $('.manage').hidden = true
    return
  }
  $('.manage').hidden = false
  const items = await api(base() + '/records')
  if (version !== revision) return
  records = items
  const {space,metric} = info().spec
  $('#spec').textContent = space.model + '  ·  ' + space.dimensions + 'D'
  $('#metric').textContent = ['Cosine','Dot product','Euclidean'][metric] + ' · ' + ['Flat','IVF','HNSW'][info().spec.index]
  if (reset) {
    $('#text').value = department() === 'teams' ? 'Man Utd' : records[0]?.text || ''
    $('#filters').replaceChildren()
    const keys = new Set(records.flatMap(r => Object.keys(r.metadata)))
    for (const key of keys) {
      const label = node('label',key)
      const select = node('select')
      select.name = key
      select.add(new Option('All',''))
      const values = new Set(records.map(r => r.metadata[key]).filter(Boolean))
      for (const value of values) select.add(new Option(value,value))
      label.append(select)
      $('#filters').append(label)
    }
    $('#toggle').disabled = !keys.size
    $('#toggle').lastChild.textContent = 'Filters'
    $('#filters').hidden = true
    $('#toggle').setAttribute('aria-expanded','false')
  }
  if (page === 'collections') showRecords()
  else if (views[page]) await views[page](base(),records,info())
  else if (records.length) {
    await runQuery()
  } else {
    $('#rows').replaceChildren(node('p','Import records in Collections to start searching.','empty'))
    $('#timing').textContent = $('#count').textContent = ''
    $('#details').hidden = true
  }
}
async function runQuery() {
  const text = $('#text').value.trim()
  const raw = info().spec.space.model === 'custom' && records.find(r => r.text === text)
  if (raw) {
    const current = revision
    const row = await api(base() + '/record?id=' + encodeURIComponent(raw.id))
    if (current === revision) await search(row.vector)
  } else {
    await search(text.startsWith('[') ? JSON.parse(text) : undefined)
  }
}
action('#query',runQuery)
action('#create', async form => {
  const data = new FormData(form)
  const name = data.get('name')
  await api('collections/' + name,'PUT',{space:{model:data.get('model'),dimensions:Number(data.get('width'))},
    metric:form.elements.metric.selectedIndex,index:form.elements.index.selectedIndex})
  form.reset()
  await refresh(name)
})
action('#import',async form => {
  const file = form.querySelector('input').files[0]
  const text = await file.text()
  const rows = file.name.toLowerCase().endsWith('.csv') ? parseCsv(text) : JSON.parse(text)
  await api(base() + '/records','POST',rows)
  form.reset()
  await refresh(department())
})
$('#toggle').onclick = () => {
  $('#filters').hidden = !$('#filters').hidden
  $('#toggle').setAttribute('aria-expanded',String(!$('#filters').hidden))
}
$('#filters').onchange = () => {
  const count = Object.keys(filters()).length
  $('#toggle').lastChild.textContent = count ? 'Filters (' + count + ')' : 'Filters'
  showError()
  runQuery().catch(showError)
}
collection.onchange = () => navigate(true).catch(showError)
window.onhashchange = () => navigate().catch(showError)
api('labels').then(labels => {
  $('#labels').replaceChildren(...labels.map(x => new Option(x,x)))
  return refresh()
}).catch(showError)
