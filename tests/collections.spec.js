import {test, expect} from '@playwright/test'

test('hide old record actions until the new selection has loaded', async ({page}) => {
  await page.goto('/#collections')
  await expect(page.locator('#records button').first()).toBeVisible()
  let release
  const loaded = new Promise(resolve => { release = resolve })
  await page.route('**/players/records', async route => {
    await loaded
    await route.continue()
  })
  await page.selectOption('#collection', 'players')
  await expect(page.locator('#records button')).toHaveCount(0)
  await expect(page.locator('#import')).toBeHidden()
  release()
  await expect(page.locator('#current')).toContainText('players')
})

test('retain the submitted collection while reading an import file', async ({page}) => {
  await page.goto('/#collections')
  await expect(page.locator('#current')).toContainText('teams')
  await page.setInputFiles('#import input', {
    name:'teams.csv', mimeType:'text/csv', buffer:Buffer.from('id,text\nabc,United')
  })
  await page.evaluate(() => {
    const read = File.prototype.text
    File.prototype.text = async function() {
      await new Promise(resolve => { window.finishRead = resolve })
      return read.call(this)
    }
  })
  await page.route('**/records', route => route.request().method() === 'POST'
    ? route.fulfill({json:0}) : route.continue())
  await page.click('#import button')
  await page.waitForFunction(() => Boolean(window.finishRead))
  await page.selectOption('#collection','players')
  await expect(page.locator('#current')).toContainText('players')
  const posted = page.waitForRequest(req => req.method() === 'POST')
  await page.evaluate(() => window.finishRead())
  expect(new URL((await posted).url()).pathname).toBe('/api/collections/teams/records')
  await expect(page.locator('#collection')).toHaveValue('players')
})
