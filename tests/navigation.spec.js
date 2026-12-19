import {test, expect} from '@playwright/test'

test('discard an old projection even when its response body arrives late', async ({page}) => {
  await page.addInitScript(() => {
    const read = Response.prototype.json
    Response.prototype.json = async function() {
      const result = await read.call(this)
      if (this.url.endsWith('/teams/projection')) {
        await new Promise(resolve => { window.releaseProjection = resolve })
      }
      return result
    }
  })
  await page.goto('/#explorer')
  await page.waitForFunction(() => Boolean(window.releaseProjection))
  await page.selectOption('#collection', 'players')
  const description = page.locator('#explorer .plot p').first()
  await expect(description).toContainText('players')
  await page.evaluate(() => window.releaseProjection())
  await expect(description).toContainText('players')
  await expect(page.getByRole('alert')).toBeHidden()
})

test('cancel the previous search when switching collections', async ({page}) => {
  await page.goto('/')
  await expect(page.locator('#query')).toHaveAttribute('aria-busy', 'false')
  await expect(page.locator('#scopes button').first()).toBeVisible()
  await page.evaluate(() => {
    const request = window.fetch
    window.fetch = (url, options) => {
      if (url.endsWith('/teams/search')) {
        window.waitingForTeams = true
        return new Promise((resolve, reject) => {
          options.signal.addEventListener('abort', () => {
            window.canceledTeams = true
            reject(options.signal.reason)
          })
        })
      }
      return request(url, options)
    }
  })
  await page.fill('#text', 'Man United')
  await page.click('#query .primary')
  await page.waitForFunction(() => window.waitingForTeams)
  await page.locator('#scopes').getByText('Players').click()
  await page.waitForFunction(() => window.canceledTeams)
  await expect(page.locator('#query')).toHaveAttribute('data-collection', 'players')
  await expect(page.locator('#query')).toHaveAttribute('aria-busy', 'false')
  await expect(page.getByRole('alert')).toBeHidden()
})

test('retain a newer selection while creation finishes', async ({page}) => {
  await page.goto('/#collections')
  await expect(page.locator('#current')).toContainText('teams')
  let finish
  const created = new Promise(resolve => { finish = resolve })
  await page.route('**/collections/reserves', async route => {
    await created
    await route.fulfill({status:204})
  })
  await page.route('**/api/collections', async route => {
    const response = await route.fetch()
    const rows = await response.json()
    await route.fulfill({json:[...rows, {...rows[0],name:'reserves'}]})
  })
  await page.fill('#create [name=name]', 'reserves')
  const submitted = page.waitForRequest('**/collections/reserves')
  await page.click('#create button')
  await submitted
  await page.selectOption('#collection', 'players')
  await expect(page.locator('#current')).toContainText('players')
  finish()
  await expect(page.locator('#collection option[value=reserves]')).toHaveCount(1)
  await expect(page.locator('#collection')).toHaveValue('players')
})
