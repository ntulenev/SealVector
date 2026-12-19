export function parseCsv(text) {
  const rows = []
  let row = [], field = '', quoted = false
  for (let i=0; i<=text.length; i++) {
    const ch = text[i] ?? '\n'
    if (ch === '"') {
      if (quoted && text[i+1] === '"') { field += '"'; i++ }
      else quoted = !quoted
    } else if (!quoted && (ch === ',' || ch === '\n')) {
      row.push(field.trim())
      field = ''
      if (ch === '\n') {
        if (row.some(Boolean)) rows.push(row)
        row = []
      }
    } else field += ch
  }
  const header = rows.shift() || []
  if (quoted || !header.includes('id') || !header.includes('text') || new Set(header).size !== header.length)
    throw new Error('CSV needs unique headers including id and text, and balanced quotes.')
  return rows.map(values => {
    if (values.length !== header.length) throw new Error('CSV row length differs from its header.')
    const {id,text,...metadata} = Object.fromEntries(header.map((h,i) => [h,values[i]]))
    return {id,text,metadata}
  })
}
