import { parseCsv } from './csv.js'
import { $, api, node, showError } from './ui.js'

export function manageCollections(action, department, refresh) {
  action('#create', async form => {
    const previous = department()
    const data = new FormData(form)
    const name = data.get('name')
    await api('collections/' + name,'PUT',{space:{model:data.get('model'),dimensions:Number(data.get('width'))},
      metric:form.elements.metric.selectedIndex,index:form.elements.index.selectedIndex})
    form.reset()
    await refresh(previous === department() ? name : department())
  })
  action('#import',async form => {
    const name = department()
    const path = 'collections/' + name
    const file = form.querySelector('input').files[0]
    const text = await file.text()
    const rows = file.name.toLowerCase().endsWith('.csv') ? parseCsv(text) : JSON.parse(text)
    await api(path + '/records','POST',rows)
    if (department() === name) {
      form.reset()
      await refresh(name)
    }
  })
}

export function showRecords(records, department, refresh) {
  const name = department()
  const path = 'collections/' + name
  $('#current').textContent = name + ' · ' + records.length + ' records'
  $('#settings').textContent = $('#spec').textContent + ' · ' + $('#metric').textContent
  $('#records').replaceChildren()
  for (const row of records) {
    const entry = node('div',null,'entry')
    const remove = node('button','Delete')
    remove.onclick = async () => {
      if (!confirm('Delete ' + row.text + '?')) return
      try {
        await api(path + '/record?id=' + encodeURIComponent(row.id),'DELETE')
        if (department() === name) await refresh(name)
      } catch (error) { showError(error) }
    }
    entry.append(node('span',row.id + ' · ' + row.text),remove)
    $('#records').append(entry)
  }
}
