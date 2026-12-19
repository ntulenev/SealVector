import {defineConfig} from '@playwright/test'
const baseURL = 'http://127.0.0.1:5274'
export default defineConfig({
  use:{baseURL,viewport:{width:1440,height:940}},
  webServer:{command:'dotnet run --no-launch-profile --project ../src/Playground -- --urls '+baseURL,
    url:baseURL,timeout:180000},
  workers:1
})
