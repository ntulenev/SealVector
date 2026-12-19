import { $ } from './ui.js'

let current

// A newer view owns the screen. Submitted writes have their own lifetime.
export function beginView() {
  current?.abort()
  current = new AbortController()
  return current.signal
}

export function selectPage() {
  const hash = location.hash.slice(1)
  const page = ['collections', 'explorer', 'benchmarks', 'resolution'].includes(hash) ? hash : 'search'
  document.querySelectorAll('main>section').forEach(section => section.hidden = section.id !== page)
  document.querySelectorAll('nav a').forEach(link => {
    const active = link.hash === '#' + page
    if (active) {
      link.setAttribute('aria-current', 'page')
      $('h1').textContent = page === 'search' ? 'Sports search' : link.textContent
    } else link.removeAttribute('aria-current')
  })
  document.title = $('h1').textContent + ' · SealVector'
  return page
}
