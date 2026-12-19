export const $ = selector => document.querySelector(selector)

export function node(tag, content, className) {
  const item = document.createElement(tag)
  if (content != null) item.textContent = content
  if (className) item.className = className
  return item
}

export function icon(name) {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg')
  const use = document.createElementNS(svg.namespaceURI, 'use')
  use.setAttribute('href', '/icons.svg#' + name)
  svg.setAttribute('aria-hidden', 'true')
  svg.append(use)
  return svg
}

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
