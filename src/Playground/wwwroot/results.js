import { explain } from './explain.js'
import { $, icon, node } from './ui.js'

const columns = new Map([
  ['teams', ['Team', 'country']],
  ['players', ['Player', 'team']],
  ['championships', ['Championship', 'format']]
])
const squad = {sport:'Football', country:'England', gender:'Men', age:'Senior'}
const badges = new Map([
  ['mun', 'united'], ['mun-w', 'united'], ['mun-19', 'united'], ['mun-21', 'united'], ['man', 'fc']
])

const flags = new Map([
  ['England', 'gb-eng'], ['USA', 'us'], ['Canada', 'ca'], ['Australia', 'au'],
  ['Germany', 'de'], ['Italy', 'it'], ['Spain', 'es'], ['France', 'fr']
])
const clubColors = new Map([
  ['mci', '#81c8f3'], ['lee', '#ede047'], ['new', '#e0e6ea'], ['whu', '#983752'],
  ['liv', '#ce2649'], ['ars', '#ef3740'], ['che', '#2259c4'], ['shu', '#c02333'],
  ['cam', '#ffc746'], ['dc', '#252730'], ['atl', '#a82f42'], ['mu', '#2f507e'],
  ['bay', '#db2342'], ['inter', '#395adb'], ['bvb', '#f7da22'], ['rma', '#efeff4'],
  ['bar', '#922453'], ['psg', '#294583'], ['utd', '#406376']
])

function badge(row, collection) {
  const item = node('span', null, 'badge')
  const crest = collection === 'teams' && badges.get(row.id)
  if (crest) {
    const image = node('img')
    image.alt = ''
    image.src = '/' + crest + '.svg'
    item.append(image)
  } else if (collection === 'teams' && clubColors.has(row.id)) {
    const shield = node('span', row.id.toUpperCase(), 'shield')
    shield.style.setProperty('--club', clubColors.get(row.id))
    item.append(shield)
  } else {
    item.classList.add('generic', columns.has(collection) ? collection : 'custom')
    item.append(icon(columns.has(collection) ? collection : 'database'))
  }
  return item
}

function attribute(key, value) {
  const item = node('span', value, 'attribute')
  if (key === 'country' && flags.has(value)) {
    const flag = node('img')
    flag.src = '/flags/' + flags.get(value) + '.svg'
    flag.alt = ''
    item.prepend(flag)
  }
  return item
}

function review(row) {
  const conflicts = Object.keys(squad).filter(key => row.metadata[key] !== squad[key])
  const match = row.id === 'mun' && row.text === 'Manchester United' && !conflicts.length
  const note = node('div', null, match ? 'note' : 'note warn')
  const title = match ? 'Confirmed alias' : conflicts.length ? 'Keep separate' : 'Review required'
  const reason = match ? '“Man Utd” matches the sport, country, gender and age group of this squad.'
    : conflicts.length ? 'Missing or conflicting attributes include ' + conflicts.join(', ') + '.'
    : 'Matching attributes alone cannot confirm this club.'
  note.append(icon(match ? 'check' : 'info'), node('strong', title), node('p', reason))
  return note
}

function identifier(id) {
  const line = node('div', 'ID · ' + id)
  line.id = 'identifier'
  const copy = node('button', null, 'plain')
  copy.setAttribute('aria-label', 'Copy record ID')
  copy.title = 'Copy record ID'
  copy.append(icon('copy'))
  const status = node('span')
  status.setAttribute('role', 'status')
  copy.onclick = async () => {
    try {
      await navigator.clipboard.writeText(id)
      status.textContent = 'Copied'
    } catch {
      status.textContent = 'Clipboard unavailable'
    }
  }
  line.append(copy, status)
  return line
}

function evidence(row) {
  const box = node('section', null, 'evidence')
  const heading = node('div')
  heading.append(node('strong', 'Hybrid score'), node('strong', row.hybrid.combined.toFixed(5)))
  box.append(heading)
  for (const [label, score] of [['Vector', row.hybrid.vector], ['Label', row.hybrid.lexical]]) {
    const line = node('div')
    const bar = node('progress')
    bar.setAttribute('aria-label', label + ' similarity')
    bar.value = score
    line.append(node('span', label), bar, node('span', score.toFixed(3)))
    box.append(line)
  }
  box.append(node('small', 'Equal weights · Raw vector score ' + row.score.toFixed(5)))
  return box
}

function inspect(row, button, context, reveal = false) {
  const {collection, query, openExplorer} = context
  for (const hit of $('#rows').children) hit.setAttribute('aria-pressed', String(hit === button))
  const details = $('#details')
  const profile = node('div', null, 'profile')
  const title = node('div')
  title.append(node('h3', row.text), identifier(row.id))
  profile.append(badge(row, collection), title)
  const list = node('dl')
  const keys = new Set([...Object.keys(squad), ...Object.keys(row.metadata).sort()])
  for (const key of keys) {
    if (!Object.hasOwn(row.metadata, key)) continue
    const field = node('div')
    const label = node('dt', key === 'age' ? 'Age group' : key)
    label.prepend(icon(Object.hasOwn(squad, key) ? key : 'layers'))
    const value = node('dd')
    value.append(attribute(key, row.metadata[key]))
    field.append(label, value)
    list.append(field)
  }
  details.replaceChildren(profile, list)
  if (row.hybrid) details.insertBefore(evidence(row), list)
  if (columns.has(collection) && row.metadata.sport !== 'Basketball') {
    details.prepend(node('div', null, 'stadium'))
  }
  if (collection === 'teams' && query.toLowerCase() === 'man utd') details.append(review(row))
  const explore = node('button', 'Open in vector explorer', 'explore')
  explore.append(icon('open'))
  explore.onclick = () => openExplorer(row.id)
  const back = node('button', 'Back to results', 'plain back')
  back.onclick = () => button.focus()
  if (context.response.explanation) {
    const why = node('button', 'Explain result', 'explore explain')
    why.prepend(icon('chart'))
    why.onclick = () => explain(row, context)
    details.append(why)
  }
  details.append(explore, back)
  details.hidden = false
  if (reveal && matchMedia('(max-width: 960px)').matches) {
    details.focus({preventScroll:true})
    details.scrollIntoView({block:'start'})
  }
}

function scoreValue(score, metric) {
  const value = node('span', null, 'value')
  const bar = node('progress')
  bar.setAttribute('aria-hidden', 'true')
  bar.value = metric === 2 ? 1/(1+score) : metric === 1 ? 0.5 + Math.atan(score)/Math.PI : Math.max(0, score)
  value.append(bar, node('span', score.toFixed(5)))
  return value
}

function hitButton(row, index, key, context) {
  const {collection, metric} = context
  const button = node('button', null, 'column hit')
  const name = node('span', null, 'name')
  const label = node('span', row.text)
  const {sport, gender, age, position} = row.metadata
  const subtitle = [sport, gender, age, position].filter(Boolean).join(' · ')
  if (subtitle || key) label.append(node('small', subtitle || row.id))
  name.append(badge(row, collection), label)
  const field = attribute(key, key ? row.metadata[key] || '—' : row.id)
  button.append(node('span', String(index + 1).padStart(2, '0'), 'rank'), name, field,
    row.hybrid ? scoreValue(row.hybrid.combined, 0) : scoreValue(row.score, metric), icon('right'))
  button.onclick = () => inspect(row, button, context, true)
  button.onkeydown = event => {
    if (!['ArrowDown', 'ArrowUp'].includes(event.key)) return
    event.preventDefault()
    const next = event.key === 'ArrowDown' ? button.nextElementSibling : button.previousElementSibling
    next?.focus()
  }
  return button
}

export function clearResults(status, message) {
  $('#rows').replaceChildren()
  $('#details').hidden = true
  $('#elapsed').replaceChildren()
  $('#timing').replaceChildren()
  $('#count').textContent = status
  $('.heads').hidden = true
  if (message) $('#rows').append(node('p', message, 'empty'))
}

export function renderResults(response, context) {
  const {hits, embeddingMs, searchMs, tokens} = response
  const {collection, metric, total} = context
  const [entity, key] = columns.get(collection) || ['Record', null]
  $('#count').textContent = hits.length + ' of ' + total
  $('#elapsed').replaceChildren(icon('clock'), (embeddingMs + searchMs).toFixed(2) + ' ms')
  $('#elapsed').title = 'Embedding and index time'
  const source = node('span', context.source, 'source')
  if (context.source === 'OpenAI') source.prepend(icon('spark'))
  $('#timing').replaceChildren(source, node('span', 'Embedding ' + embeddingMs.toFixed(2) + ' ms'),
    node('span', 'Search ' + searchMs.toFixed(3) + ' ms'), node('span', tokens + ' tokens'))
  if (!hits.length) {
    $('#rows').append(node('p', 'No matching records. Try another query or reset the filters.', 'empty'))
    return
  }
  $('.heads').hidden = false
  $('#entity').textContent = entity
  $('#attribute').textContent = key || 'ID'
  $('#score').textContent = hits[0].hybrid ? 'Hybrid score' : ['Similarity', 'Dot product', 'Distance'][metric]
  const buttons = hits.map((row, index) => hitButton(row, index, key, context))
  $('#rows').replaceChildren(...buttons)
  inspect(hits[0], buttons[0], context)
}
