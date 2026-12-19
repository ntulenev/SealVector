import { resolution } from './resolution.js'
import { manageCollections, showRecords } from './collections.js'
import { beginView, selectPage } from './navigation.js'
import { explore } from './analysis.js'
import { compare } from './benchmarks.js'
import { $, api, icon, node, showError } from './ui.js'
import { closeSuggestions, setSuggestions } from './suggestions.js'
import { clearResults, renderResults } from './results.js'

const collection = $('#collection')
const sports = ['teams', 'players', 'championships']
const names = new Map([
  ['sport', 'All sports'], ['country', 'All countries'], ['gender', 'All genders'],
  ['age', 'All ages'], ['team', 'All teams'], ['position', 'All positions'], ['format', 'All formats']
])
const compact = matchMedia('(max-width: 760px)')
let catalog = [], records = [], labels = [], focusId
let capabilities

for (const el of document.querySelectorAll('[data-icon]')) el.prepend(icon(el.dataset.icon))

function action(element, fn) {
  $(element).onsubmit = async event => {
    event.preventDefault()
    showError()
    try { await fn(event.target) } catch (error) { showError(error) }
  }
}

function department() { return collection.value }
function base() { return 'collections/' + department() }
function info() { return catalog.find(c => c.name === department()) }
function filters() {
  return Object.fromEntries([...$('#filters').querySelectorAll('select')].filter(s => s.value).map(s => [s.name, s.value]))
}

function updateFilters() {
  const count = Object.keys(filters()).length
  $('#toggle').lastChild.textContent = count ? 'Filters (' + count + ')' : 'Filters'
  $('#reset').hidden = !count
  for (const select of document.querySelectorAll('#filters select')) {
    select.classList.toggle('applied', Boolean(select.value))
  }
}

function expandFilters(expanded) {
  $('#filters').hidden = !expanded
  $('#toggle').setAttribute('aria-expanded', String(expanded))
}

function setupQuery() {
  const name = department()
  $('#text').value = name === 'teams' ? 'Man Utd' : records[0]?.text || ''
  $('.ranking').hidden = info().spec.space.model === 'custom'
  selectMode(false)
  $('#text').placeholder = 'Search ' + name.replaceAll('_', ' ') + '…'
  const texts = records.map(r => r.text)
  setSuggestions(capabilities.hasReplay ? [...texts, ...labels] : texts)
  $('#filters').replaceChildren()
  const keys = new Set(records.flatMap(r => Object.keys(r.metadata)))
  for (const key of new Set([...names.keys(), ...keys])) {
    if (!keys.has(key)) continue
    const select = node('select')
    select.name = key
    select.setAttribute('aria-label', 'Filter by ' + key)
    select.add(new Option(names.get(key) || 'All · ' + key, ''))
    const values = new Set(records.map(r => r.metadata[key]).filter(Boolean))
    for (const value of [...values].sort()) select.add(new Option(value, value))
    $('#filters').append(select)
  }
  $('#toggle').hidden = !keys.size
  expandFilters(!compact.matches)
  updateFilters()
}

function showCollections(page) {
  const useScopes = page === 'search' && catalog.length && catalog.every(c => sports.includes(c.name))
  $('.picker').hidden = Boolean(useScopes)
  $('#scopes').hidden = !useScopes
  if (!useScopes) return
  const scopes = sports.filter(name => catalog.some(c => c.name === name))
  $('#scopes').replaceChildren(...scopes.map(name => {
    const button = node('button', name[0].toUpperCase() + name.slice(1))
    button.prepend(icon(name))
    button.setAttribute('aria-pressed', String(name === department()))
    button.onclick = () => {
      if (collection.value === name) return
      collection.value = name
      collection.onchange()
      $('#scopes [aria-pressed=true]')?.focus({preventScroll:true})
    }
    return button
  }))
}

async function refresh(name = 'teams') {
  const signal = beginView()
  const updated = await api('collections', 'GET', undefined, signal)
  if (signal.aborted) return
  catalog = updated
  collection.replaceChildren(...catalog.map(c => new Option(c.name,c.name)))
  if (catalog.some(c => c.name === name)) collection.value = name
  await navigate(true)
}

async function navigate(reset = false) {
  const signal = beginView()
  busy(false)
  $('#model').hidden = true
  $('.status').hidden = false
  window.scrollTo(0, 0)
  showError()
  const page = selectPage()
  showCollections(page)
  if (page === 'resolution') {
    $('.picker').hidden = true
    await resolution(labels, signal)
    return
  }
  if (!info()) {
    if (page !== 'collections') location.hash = 'collections'
    $('.manage').hidden = true
    return
  }
  $('.manage').hidden = true
  $('#records').replaceChildren()
  if (page === 'search') clearResults('Loading…')
  $('#query').inert = true
  const [items, embedding] = await Promise.all([
    api(base() + '/records', 'GET', undefined, signal),
    api(base() + '/embedding', 'GET', undefined, signal)
  ])
  if (signal.aborted) return
  records = items
  capabilities = embedding
  const {space, metric, index} = info().spec
  if (embedding.openAiEnabled) {
    $('.status').hidden = true
    $('#model').replaceChildren(icon('spark'), 'OpenAI · ' + space.model)
    $('#model').title = 'Live embeddings enabled · ' + space.dimensions + ' dimensions'
    $('#model').hidden = false
    $('#vector-space').textContent = space.model + ' · ' + space.dimensions + ' dimensions'
  }
  $('#spec').replaceChildren(icon('layers'), space.model + ' · ' + space.dimensions + 'D')
  $('#metric').textContent = ['Cosine','Dot product','Euclidean'][metric] + ' · ' + ['Flat','IVF','HNSW'][index]
  if (reset || $('#query').dataset.collection !== department()) {
    setupQuery()
    $('#query').dataset.collection = department()
  }
  $('#query').inert = false
  const selected = focusId
  focusId = undefined
  if (page === 'collections') {
    showRecords(records, department, refresh)
    $('.manage').hidden = false
  }
  else if (page === 'explorer') await explore(base(), records, info(), selected, signal)
  else if (page === 'benchmarks') await compare(base(), records, signal)
  else if (records.length) await runQuery()
  else clearResults('0 records', 'Import records in Collections to start searching.')
}

function busy(pending, live = false) {
  $('#query .primary').disabled = pending
  $('#query').setAttribute('aria-busy', String(pending))
  $('#vectorizing').hidden = !live
  $('#model').classList.toggle('working', live)
}

const sourceLabels = new Map([
  ['Replay', 'Saved vector'], ['Cache', 'Cached vector'], ['OpenAI', 'OpenAI'],
  ['Local', 'Local'], ['Supplied', 'Supplied vector'], ['Unspecified', 'Provider']
])

function embeddingSource(text) {
  if (capabilities.hasReplay && labels.some(label => label.toLowerCase() === text.toLowerCase())) {
    return 'Saved vector'
  }
  if (capabilities.openAiEnabled) return 'OpenAI'
  return 'Local'
}

function selectMode(hybrid) {
  $('#vector').setAttribute('aria-pressed', String(!hybrid))
  $('#hybrid').setAttribute('aria-pressed', String(hybrid))
}

for (const mode of document.querySelectorAll('.ranking button')) {
  mode.onclick = () => {
    if (mode.getAttribute('aria-pressed') === 'true') return
    selectMode(mode.id === 'hybrid')
    $('#query').requestSubmit()
  }
}

async function runQuery() {
  closeSuggestions()
  const signal = beginView()
  const text = $('#text').value.trim()
  const topK = Number($('#k').value)
  const filter = filters()
  const path = base()
  let indicator
  busy(true)
  clearResults('Searching…')
  try {
    const raw = info().spec.space.model === 'custom' && records.find(r => r.text === text)
    const vector = raw ? (await api(path + '/record?id=' + encodeURIComponent(raw.id), 'GET', undefined, signal)).vector
      : text.startsWith('[') ? JSON.parse(text) : undefined
    if (signal.aborted) return
    if (vector) selectMode(false)
    const hybrid = $('#hybrid').getAttribute('aria-pressed') === 'true'
    const source = vector ? 'Supplied vector' : embeddingSource(text)
    if (source === 'OpenAI' && text) {
      indicator = setTimeout(() => {
        if (signal.aborted) return
        busy(true, true)
        $('#count').textContent = 'Embedding…'
      }, 120)
    }
    const response = await api(path + '/search', 'POST', {
      ...(vector ? {vector} : {text, hybrid}), topK, filter, explain:true
    }, signal)
    if (signal.aborted) return
    renderResults(response, {
      response, path, space:info().spec.space, records,
      collection:department(), metric:info().spec.metric, total:records.length, query:text,
      source:sourceLabels.get(response.source) ?? (response.cacheHit ? 'Cached vector' : source),
      openExplorer(id) {
        focusId = id
        location.hash = 'explorer'
      }
    })
  } catch (error) {
    if (signal.aborted) return
    clearResults('Search failed', 'Check the query and try again.')
    showError(error instanceof SyntaxError ? new Error('Enter a valid JSON array of numbers.') : error)
  } finally {
    clearTimeout(indicator)
    if (!signal.aborted) busy(false)
  }
}

action('#query',runQuery)
manageCollections(action, department, refresh)

compact.onchange = () => expandFilters(!compact.matches)
$('#toggle').onclick = () => expandFilters($('#filters').hidden)
$('#filters').onchange = () => {
  updateFilters()
  $('#query').requestSubmit()
}
$('#reset').onclick = () => {
  for (const select of document.querySelectorAll('#filters select')) select.value = ''
  $('#filters').onchange()
}
collection.onchange = () => navigate(true).catch(showError)
window.onhashchange = () => {
  if (catalog.length) navigate().catch(showError)
}
api('labels').then(captured => {
  labels = captured
  return refresh()
}).catch(showError)
