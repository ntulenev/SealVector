import { $, api, node, showError } from './ui.js'

const examples = [
  ['Man Utd', 'England', 'Men'],
  ['United', 'England', 'Men'],
  ['Manchestr United', 'England', 'Men'],
  ['Bayern München', 'Germany', 'Men'],
  ['Man United Women', 'England', 'Women']
]
const fields = {sport:'Sport',country:'Country',gender:'Gender',age:'Age group'}
const form = $('#feed')
const region = $('#resolution-result')
let sequence = 0

export async function resolution(labels, signal) {
  const request = ++sequence
  region.replaceChildren()
  const [teams, capability] = await Promise.all([
    api('collections/teams/records', 'GET', undefined, signal),
    api('collections/teams/embedding', 'GET', undefined, signal)
  ])
  if (signal.aborted || request !== sequence || $('#resolution').hidden) return
  for (const key of Object.keys(fields)) {
    const values = [...new Set(teams.map(t => t.metadata[key]).filter(Boolean))].sort()
    form.elements[key].replaceChildren(new Option('Unknown',''), ...values.map(value => new Option(value,value)))
  }
  $('#feed-labels').replaceChildren(...labels.map(label => new Option(label,label)))
  $('#feed-note').textContent = capability.openAiEnabled
    ? 'New labels use live OpenAI embeddings. Review is a separate action.'
    : 'Offline embeddings · Choose a sample or a captured label. No live embedding calls.'
  $('#example').onchange = loadExample
  form.onsubmit = event => {
    event.preventDefault()
    resolve(false, signal)
  }
  form.oninput = () => {
    sequence++
    region.replaceChildren()
  }
  loadExample()
}

function loadExample() {
  const [text,country,gender] = examples[$('#example').selectedIndex]
  const sample = {text,country,gender,sport:'Football',age:'Senior'}
  for (const [key,value] of Object.entries(sample)) form.elements[key].value = value
  form.requestSubmit()
}

async function resolve(review, signal) {
  const request = ++sequence
  const {text,...squad} = Object.fromEntries(new FormData(form))
  for (const key in squad) if (!squad[key]) delete squad[key]
  showError()
  region.replaceChildren(node('p', review ? 'Reviewing compatible teams…' : 'Comparing squads…','empty'))
  try {
    const result = await api('resolution' + (review ? '?review=true' : ''),'POST',{text:text.trim(),squad}, signal)
    if (signal.aborted || request !== sequence || $('#resolution').hidden) return
    render(result,squad,signal)
  } catch (error) {
    if (signal.aborted || request !== sequence || $('#resolution').hidden) return
    region.replaceChildren()
    showError(error)
  }
}

function render(result,squad,signal) {
  const list = node('div',null,'panel choices')
  const inspector = node('aside',null,'panel decision')
  const head = node('div',null,'summary')
  const count = result.candidates.filter(c => c.eligible).length
  head.append(node('h2','Canonical teams'),node('span',count + ' eligible · ' + result.candidates.length + ' ranked'))
  list.append(head)
  const buttons = new Map()
  const chosen = result.confirmed || result.suggested
  let operator
  function select(candidate) {
    const {hit,eligible,conflicts} = candidate
    for (const [id,button] of buttons) button.setAttribute('aria-pressed',String(hit.id === id))
    const status = outcome(candidate,result)
    const label = node('strong',status.text,'verdict ' + status.style)
    inspector.replaceChildren(label,node('h3',hit.text))
    const table = node('table')
    const row = node('tr')
    for (const name of ['Attribute','Incoming','Canonical']) row.append(node('th',name))
    table.append(row)
    for (const [key,name] of Object.entries(fields)) {
      const field = node('tr',null,conflicts.includes(key) ? 'mismatch' : '')
      field.append(node('td',name),node('td',squad[key] || 'Unknown'),node('td',hit.metadata[key] || 'Unknown'))
      table.append(field)
    }
    const reason = conflicts.length ? 'Conflicting attributes · ' + conflicts.map(k => fields[k]).join(', ')
      : !eligible ? 'Complete all squad attributes before linking.'
      : result.confirmed === hit.id ? 'Unique name or registered alias with all four attributes verified.'
      : result.confirmed ? 'Another compatible team has a confirmed identity.'
      : 'The name alone cannot confirm this identity. Check the source before linking.'
    const signals = node('p','Vector ' + hit.hybrid.vector.toFixed(3) + '  ·  Label ' + hit.hybrid.lexical.toFixed(3))
    inspector.append(table,node('p',reason),signals)
    if (result.reviewed) inspector.append(node('p',
      (result.suggested ? 'AI suggestion · ' + result.suggested : 'AI abstained') +
      ' · ' + result.inputTokens + ' in / ' + result.outputTokens + ' out'))
    if (operator) {
      const undo = node('button','Undo decision')
      undo.onclick = () => { operator = null; select(candidate) }
      inspector.append(node('p',operator + ' · This comparison only','operator'),undo)
    } else if (!result.confirmed && eligible) {
      const actions = node('div',null,'resolution-actions')
      const link = node('button','Link team','primary')
      const defer = node('button','Keep separate')
      link.onclick = () => { operator = 'Linked to ' + hit.text; select(candidate) }
      defer.onclick = () => { operator = 'No link selected'; select(candidate) }
      actions.append(link,defer)
      inspector.append(actions)
      if (result.canReview && !result.reviewed) {
        const ask = node('button','Request AI review · paid','plain')
        ask.onclick = () => resolve(true, signal)
        inspector.append(ask)
      }
    }
  }
  for (const candidate of result.candidates) {
    const {hit} = candidate
    const status = outcome(candidate,result)
    const button = node('button',null,'candidate')
    const name = node('span',hit.text)
    name.append(node('small',[hit.metadata.country,hit.metadata.gender,hit.metadata.age].filter(Boolean).join(' · ')))
    button.append(name,node('span',hit.hybrid.combined.toFixed(4),'rank'),node('span',status.text,'verdict ' + status.style))
    button.onclick = () => select(candidate)
    buttons.set(hit.id,button)
    list.append(button)
  }
  if (!buttons.size) {
    region.replaceChildren(node('p','The teams collection is empty.','empty'))
    return
  }
  region.replaceChildren(list,inspector)
  const initial = result.candidates.find(c => c.hit.id === chosen) ||
    result.candidates.find(c => c.eligible) || result.candidates[0]
  select(initial)
  buttons.get(initial.hit.id).scrollIntoView({block:'nearest'})
}

function outcome(candidate,result) {
  if (candidate.conflicts.length) return {text:'Rejected',style:'reject'}
  if (candidate.hit.id === result.confirmed) return {text:'Confirmed',style:'confirm'}
  if (candidate.hit.id === result.suggested) return {text:'AI suggestion',style:'confirm'}
  if (result.confirmed) return {text:'Alternative',style:''}
  return {text:'Manual review',style:'manual'}
}
