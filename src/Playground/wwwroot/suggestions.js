import { $, icon, node } from './ui.js'

const input = $('#text')
const list = $('#suggestions')
let options = []
let active = -1

export function closeSuggestions() {
  list.hidden = true
  input.setAttribute('aria-expanded', 'false')
  input.removeAttribute('aria-activedescendant')
  active = -1
}

export function setSuggestions(labels) {
  closeSuggestions()
  options = [...new Set(labels)]
  $('#clear').hidden = !input.value
}

function choose(item) {
  input.value = item.textContent
  closeSuggestions()
  $('#clear').hidden = false
  input.form.requestSubmit()
}

function suggest() {
  closeSuggestions()
  const query = input.value.trim().toLowerCase()
  const matches = options.filter(s => s.toLowerCase().includes(query)).slice(0, 7)
  if (!matches.length) return
  list.replaceChildren(...matches.map((text, index) => {
    const item = node('div', text)
    item.id = 'suggestion-' + index
    item.setAttribute('role', 'option')
    item.prepend(icon('search'))
    item.onpointerdown = event => event.preventDefault()
    item.onclick = () => choose(item)
    return item
  }))
  list.hidden = false
  input.setAttribute('aria-expanded', 'true')
}

input.oninput = () => {
  $('#clear').hidden = !input.value
  suggest()
}
input.onblur = closeSuggestions
input.onkeydown = event => {
  if (event.isComposing) return
  if (event.key === 'Escape') closeSuggestions()
  if (event.key === 'Enter' && active >= 0) {
    event.preventDefault()
    choose(list.children[active])
  }
  if (!['ArrowDown', 'ArrowUp'].includes(event.key)) return
  event.preventDefault()
  if (list.hidden) suggest()
  if (list.hidden) return
  const length = list.children.length
  if (active >= 0) list.children[active].removeAttribute('aria-selected')
  if (event.key === 'ArrowDown') active = (active + 1) % length
  else active = active <= 0 ? length - 1 : active - 1
  const item = list.children[active]
  item.setAttribute('aria-selected', 'true')
  input.setAttribute('aria-activedescendant', item.id)
  item.scrollIntoView({block:'nearest'})
}
$('#clear').onclick = () => {
  input.value = ''
  input.focus()
  input.oninput()
}
const help = $('#help')
$('#shortcuts').onclick = () => help.showModal()
$('#help button').onclick = () => help.close()
document.addEventListener('keydown', event => {
  if (event.ctrlKey || event.altKey || event.metaKey || document.querySelector("dialog[open]") ||
      event.target.matches('input, select, textarea')) return
  if (event.key === '?') help.showModal()
  if (event.key === '/' && !$('#search').hidden) {
    event.preventDefault()
    input.focus()
    input.select()
  }
})
