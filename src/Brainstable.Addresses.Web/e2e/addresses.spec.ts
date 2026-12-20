import { expect, test, type Page, type Route } from '@playwright/test'
import {
  garFixture,
  garHintsFixture,
  geocodeFixture,
  reverseFixture,
  routeFixture,
  warningNormalizeFixture,
  weatherStationFixture,
} from '../src/test/fixtures'

const ONE_PIXEL_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M/wHwAF/gL+X8Q5WQAAAABJRU5ErkJggg==',
  'base64',
)

interface AddressRequest {
  address: string
  minPrecision?: string
}

interface MockResult {
  status?: number
  body: unknown
}

type AddressHandler = (request: AddressRequest, attempt: number) => MockResult

interface BackendMock {
  normalizeRequests: AddressRequest[]
  geocodeRequests: AddressRequest[]
  garRequests: AddressRequest[]
  hintRequests: string[]
  reverseRequests: { latitude: number; longitude: number }[]
  routeRequests: {
    fromLatitude: number
    fromLongitude: number
    toLatitude: number
    toLongitude: number
  }[]
  weatherRequests: string[]
}

async function mockBackend(
  page: Page,
  handlers: {
    normalize?: AddressHandler
    geocode?: AddressHandler
    gar?: AddressHandler
    hints?: (query: string) => MockResult
    cadastral?: () => MockResult
    reverse?: (request: { latitude: number; longitude: number }) => MockResult
    route?: (request: {
      fromLatitude: number
      fromLongitude: number
      toLatitude: number
      toLongitude: number
    }) => MockResult
    weatherStatus?: () => MockResult
    weatherLookup?: (wmoId: string) => MockResult
    postalStatus?: () => MockResult
    postalLookup?: (index: string) => MockResult
    postalRefresh?: () => MockResult
  } = {},
): Promise<BackendMock> {
  const calls: BackendMock = {
    normalizeRequests: [],
    geocodeRequests: [],
    garRequests: [],
    hintRequests: [],
    reverseRequests: [],
    routeRequests: [],
    weatherRequests: [],
  }

  await page.route('**/tile.openstreetmap.org/**', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'image/png',
      body: ONE_PIXEL_PNG,
    })
  })

  await page.route('**/health', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ status: 'Healthy', timestamp: '2026-12-19T19:00:00Z' }),
    })
  })

  await page.route('**/api/v1/gar/hints**', async (route) => {
    const query = new URL(route.request().url()).searchParams.get('query') ?? ''
    calls.hintRequests.push(query)
    const result = handlers.hints?.(query) ?? {
      status: 200,
      body: { query, hints: [] },
    }
    await fulfillResult(route, result)
  })

  await page.route('**/api/v1/gar/index/**', async (route) => {
    const url = new URL(route.request().url())
    if (url.pathname.endsWith('/status')) {
      await fulfillResult(route, {
        body: {
          enabled: true,
          indexedObjects: 0,
          changeCount: 0,
          lastRefreshAt: null,
          lastRefreshSucceeded: null,
          lastRefreshError: null,
          refreshIntervalMinutes: 360,
        },
      })
      return
    }
    if (url.pathname.endsWith('/changes')) {
      await fulfillResult(route, { body: { items: [] } })
      return
    }
    await route.fulfill({ status: 404, body: 'Not found' })
  })

  await page.route('**/api/v1/gar/objects/by-cadastral-number**', async (route) => {
    const result = handlers.cadastral?.() ?? { status: 404, body: {} }
    await fulfillResult(route, result)
  })

  await page.route('**/api/v1/postal-codes/**', async (route) => {
    const url = new URL(route.request().url())
    if (url.pathname.endsWith('/status')) {
      await fulfillResult(
        route,
        handlers.postalStatus?.() ?? {
          body: {
            enabled: true,
            recordCount: 0,
            lastRefreshAt: null,
            lastRefreshSucceeded: null,
            lastRefreshError: null,
            sourceUrl: null,
            refreshIntervalMinutes: 1440,
          },
        },
      )
      return
    }
    if (url.pathname.endsWith('/refresh')) {
      await fulfillResult(
        route,
        handlers.postalRefresh?.() ?? {
          body: {
            enabled: true,
            recordCount: 1,
            lastRefreshAt: '2026-12-20T09:00:00Z',
            lastRefreshSucceeded: true,
            lastRefreshError: null,
            sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
            refreshIntervalMinutes: 1440,
          },
        },
      )
      return
    }

    const index = url.pathname.split('/').pop() ?? ''
    await fulfillResult(
      route,
      handlers.postalLookup?.(index) ?? {
        status: 404,
        body: {
          title: 'Почтовый индекс не найден',
          status: 404,
          code: 'POSTAL_CODE_NOT_FOUND',
          detail: `В справочнике Почты России нет объектов для индекса ${index}.`,
          instance: url.pathname,
          traceId: 'trace-e2e',
        },
      },
    )
  })

  await page.route('**/api/v1/addresses/**', async (route: Route) => {
    const request = route.request()
    const url = new URL(request.url())

    if (url.pathname.endsWith('/reverse')) {
      const latitude = Number(url.searchParams.get('latitude'))
      const longitude = Number(url.searchParams.get('longitude'))
      calls.reverseRequests.push({ latitude, longitude })
      const result = handlers.reverse?.({ latitude, longitude }) ?? {
        status: 200,
        body: reverseFixture,
      }
      await fulfillResult(route, result)
      return
    }

    const payload = request.postDataJSON() as AddressRequest

    if (url.pathname.endsWith('/normalize')) {
      calls.normalizeRequests.push(payload)
      const result = handlers.normalize?.(payload, calls.normalizeRequests.length) ?? {
        status: 200,
        body: warningNormalizeFixture,
      }
      await fulfillResult(route, result)
      return
    }

    if (url.pathname.endsWith('/geocode')) {
      calls.geocodeRequests.push(payload)
      const result = handlers.geocode?.(payload, calls.geocodeRequests.length) ?? {
        status: 200,
        body: geocodeFixture,
      }
      await fulfillResult(route, result)
      return
    }

    if (url.pathname.endsWith('/gar/match')) {
      calls.garRequests.push(payload)
      const result = handlers.gar?.(payload, calls.garRequests.length) ?? {
        status: 200,
        body: garFixture,
      }
      await fulfillResult(route, result)
      return
    }

    await route.fulfill({ status: 404, body: 'Not found' })
  })

  await page.route('**/api/v1/routes?**', async (route) => {
    const url = new URL(route.request().url())
    const request = {
      fromLatitude: Number(url.searchParams.get('fromLatitude')),
      fromLongitude: Number(url.searchParams.get('fromLongitude')),
      toLatitude: Number(url.searchParams.get('toLatitude')),
      toLongitude: Number(url.searchParams.get('toLongitude')),
    }
    calls.routeRequests.push(request)
    const result = handlers.route?.(request) ?? { status: 200, body: routeFixture }
    await fulfillResult(route, result)
  })

  await page.route('**/api/v1/weather-stations/**', async (route) => {
    const url = new URL(route.request().url())
    if (url.pathname.endsWith('/status')) {
      await fulfillResult(
        route,
        handlers.weatherStatus?.() ?? {
          body: {
            stationCount: 0,
            withRussianNameCount: 0,
            withEnglishNameCount: 0,
            withElevationCount: 0,
            sources: [],
          },
        },
      )
      return
    }

    const wmoId = decodeURIComponent(url.pathname.split('/').pop() ?? '')
    calls.weatherRequests.push(wmoId)
    await fulfillResult(
      route,
      handlers.weatherLookup?.(wmoId) ?? {
        status: 404,
        body: {
          title: 'Метеостанция не найдена',
          status: 404,
          code: 'WEATHER_STATION_NOT_FOUND',
          detail: `В справочнике метеостанций нет записи с WMO ID ${wmoId}.`,
          instance: url.pathname,
          traceId: 'trace-e2e',
        },
      },
    )
  })

  return calls
}

async function fulfillResult(route: Route, result: MockResult) {
  await route.fulfill({
    status: result.status ?? 200,
    contentType: (result.status ?? 200) >= 400 ? 'application/problem+json' : 'application/json',
    body: JSON.stringify(result.body),
  })
}

test('главная страница показывает форму, пустые состояния и статус API', async ({ page }) => {
  await mockBackend(page)
  await page.goto('/')

  await expect(page).toHaveTitle(/Brainstable Адреса/)
  await expect(
    page.getByRole('heading', { level: 1, name: /Адрес в одну строку/i }),
  ).toBeVisible()
  await expect(page.getByText('API на связи')).toBeVisible()
  await expect(page.getByLabel('Адрес', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Найти координаты', exact: true })).toBeEnabled()
  await expect(page.getByRole('button', { name: 'Нормализовать', exact: true })).toBeEnabled()
  await expect(page.getByRole('button', { name: 'Проверить в ГАР', exact: true })).toBeEnabled()
  await expect(
    page.getByRole('heading', { name: 'Разберём адрес по составляющим' }),
  ).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Точка на карте' })).toBeVisible()
})

test('геокодирует адрес, рисует карту Sweety и сохраняет историю после перезагрузки', async ({
  page,
}) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  await page.getByLabel('Адрес', { exact: true }).fill('г Москва, ул Тверская, д 7')
  await page.getByLabel('Минимальная точность').selectOption('house')
  await page.getByRole('button', { name: 'Найти координаты', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Адрес найден' })).toBeVisible()
  await expect(page.locator('.normalized-address')).toHaveText(
    'Россия, г. Москва, ул. Тверская, д. 7',
  )
  await expect(page.locator('.precision-badge')).toHaveText('Дом')
  await expect(page.getByText('Найден дом с совпавшим номером.')).toBeVisible()
  await expect(page.locator('.coord-value').first()).toContainText('55.758339')
  await expect(page.locator('.coord-value').nth(1)).toContainText('37.611010')

  await expect(page.locator('.workspace .address-map.sweety-container')).toBeVisible()
  await expect(page.locator('.workspace .address-map .sweety-marker')).toHaveCount(1)
  await expect(page.locator('.workspace .map-popup')).toContainText('55.758339, 37.611010')
  await expect
    .poll(() => page.locator('.workspace .address-map .sweety-tile-loaded').count())
    .toBeGreaterThan(0)
  await expect(page.locator('.workspace .sweety-control-attribution')).toContainText(
    'OpenStreetMap',
  )
  await expect(page.locator('.workspace .sweety-control-attribution')).toContainText('Sweety')

  expect(calls.geocodeRequests).toEqual([
    { address: 'г Москва, ул Тверская, д 7', minPrecision: 'house' },
  ])

  const history = page.getByRole('region', { name: 'Недавние запросы' })
  await expect(history).toBeVisible()
  await expect(history.getByText('Координаты', { exact: true })).toBeVisible()
  await expect(history.getByText('55.758339, 37.611010')).toBeVisible()

  await page.reload()
  await expect(page.getByRole('heading', { name: 'Недавние запросы' })).toBeVisible()
  await page
    .getByRole('button', {
      name: 'Открыть сохранённый результат для адреса: г Москва, ул Тверская, д 7',
    })
    .click()

  await expect(page.getByRole('heading', { name: 'Адрес найден' })).toBeVisible()
  await expect(page.locator('.workspace .address-map .sweety-marker')).toHaveCount(1)
  await expect(page.locator('.coord-value').first()).toContainText('55.758339')
  expect(calls.geocodeRequests).toHaveLength(1)
})

test('нормализует адрес, показывает предупреждения и не запускает геокодер', async ({ page }) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  await page.getByLabel('Адрес', { exact: true }).fill('Москва, Тверская, 7')
  await page.getByRole('button', { name: 'Нормализовать', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Адрес приведён к стандарту' })).toBeVisible()
  await expect(page.locator('.normalized-address')).toHaveText(
    'Россия, г. Москва, ул. Тверская, д. 7',
  )
  await expect(page.locator('.warnings')).toContainText('STREET_TYPE_ASSUMED')
  await expect(page.locator('.warnings')).toContainText('HOUSE_TYPE_ASSUMED')
  await expect(page.locator('.components-grid')).toContainText('ул. Тверская')
  await expect(page.locator('.components-grid')).toContainText('д. 7')
  await expect(page.getByRole('heading', { name: 'Покажем адрес на карте' })).toBeVisible()
  await expect(page.locator('.workspace .address-map.sweety-container')).toHaveCount(0)

  expect(calls.normalizeRequests).toEqual([{ address: 'Москва, Тверская, 7' }])
  expect(calls.geocodeRequests).toEqual([])
  await expect(page.getByRole('region', { name: 'Недавние запросы' })).toContainText(
    'Нормализация',
  )
})

test('проверяет адрес по ГАР, показывает GUID и сохраняет запись истории', async ({ page }) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  await page.getByLabel('Адрес', { exact: true }).fill('г Москва, ул Тверская, д 7')
  await page.getByRole('button', { name: 'Проверить в ГАР', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Проверка по ГАР завершена' })).toBeVisible()
  await expect(page.locator('.gar-card')).toContainText('Подтверждено в ГАР')
  await expect(page.locator('.gar-guid code')).toHaveText(
    'cb983f95-4865-4320-bba0-ab6edc396ba5',
  )
  await expect(page.locator('.gar-hierarchy')).toContainText('улица Тверская')
  await expect(page.locator('.gar-guid')).toContainText('cb983f95-4865-4320-bba0-ab6edc396ba5')
  await expect(page.locator('.gar-card')).toContainText('Центральный федеральный округ')
  await expect(page.locator('.gar-card')).toContainText('Дополнительные реквизиты')
  await expect(page.locator('.workspace .address-map.sweety-container')).toHaveCount(0)
  await expect(page.getByRole('heading', { name: 'Покажем адрес на карте' })).toBeVisible()

  expect(calls.garRequests).toEqual([{ address: 'г Москва, ул Тверская, д 7' }])
  expect(calls.geocodeRequests).toEqual([])

  const history = page.getByRole('region', { name: 'Недавние запросы' })
  await expect(history.getByText('ГАР', { exact: true })).toBeVisible()
  await expect(history.getByText('ГАР: подтверждён', { exact: true })).toBeVisible()

  await page.reload()
  await page
    .getByRole('button', {
      name: 'Открыть сохранённый результат для адреса: г Москва, ул Тверская, д 7',
    })
    .click()

  await expect(page.getByRole('heading', { name: 'Проверка по ГАР завершена' })).toBeVisible()
  await expect(page.locator('.gar-guid code')).toHaveText(
    'cb983f95-4865-4320-bba0-ab6edc396ba5',
  )
  expect(calls.garRequests).toHaveLength(1)
})

test('показывает подсказки ГАР и подставляет выбранный адрес', async ({ page }) => {
  const calls = await mockBackend(page, {
    hints: () => ({ body: garHintsFixture }),
  })
  await page.goto('/')

  const input = page.getByLabel('Адрес', { exact: true })
  await input.fill('Москва, Тверская')

  const listbox = page.getByRole('listbox', { name: 'Подсказки из ГАР' })
  await expect(listbox).toBeVisible()
  await listbox.getByRole('option', { name: 'г. Москва, ул. Тверская, д. 7' }).click()

  await expect(input).toHaveValue('г. Москва, ул. Тверская, д. 7')
  await expect(listbox).toHaveCount(0)
  expect(calls.hintRequests).toContain('Москва, Тверская')
})

test('показывает ошибку точности и успешно повторяет запрос', async ({ page }) => {
  const calls = await mockBackend(page, {
    geocode: (_request, attempt) =>
      attempt === 1
        ? {
            status: 422,
            body: {
              title: 'Недостаточная точность геокодирования',
              status: 422,
              detail: 'Найден объект с точностью «улица», но требуется не ниже «дом».',
              instance: '/api/v1/addresses/geocode',
              code: 'GEOCODING_PRECISION_TOO_LOW',
              traceId: 'trace-e2e',
            },
          }
        : { body: geocodeFixture },
  })
  await page.goto('/')

  await page.getByLabel('Адрес', { exact: true }).fill('г. Москва, ул. Тверская')
  await page.getByLabel('Минимальная точность').selectOption('house')
  await page.getByRole('button', { name: 'Найти координаты', exact: true }).click()

  const errorCard = page.locator('.error-card')
  await expect(errorCard).toBeVisible()
  await expect(errorCard.getByRole('heading', { name: 'Недостаточная точность геокодирования' })).toBeVisible()
  await expect(errorCard).toContainText('GEOCODING_PRECISION_TOO_LOW')
  await expect(errorCard).toContainText('trace-e2e')
  await expect(page.getByRole('heading', { name: 'Пока без координат' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Недавние запросы' })).toHaveCount(0)

  await errorCard.getByRole('button', { name: 'Попробовать снова' }).click()

  await expect(page.getByRole('heading', { name: 'Адрес найден' })).toBeVisible()
  expect(calls.geocodeRequests).toHaveLength(2)
  expect(calls.geocodeRequests[1]).toEqual({
    address: 'г. Москва, ул. Тверская',
    minPrecision: 'house',
  })
  await expect(page.locator('.workspace .address-map .sweety-marker')).toHaveCount(1)
})

test('валидирует пустой адрес и не отправляет запрос', async ({ page }) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  await page.getByRole('button', { name: 'Найти координаты', exact: true }).click()

  await expect(page.getByRole('alert')).toContainText('Введите адрес, чтобы продолжить.')
  await expect(page.getByLabel('Адрес', { exact: true })).toBeFocused()
  await expect(page.getByLabel('Адрес', { exact: true })).toHaveAttribute('aria-invalid', 'true')
  expect(calls.geocodeRequests).toEqual([])
  expect(calls.normalizeRequests).toEqual([])
})

test('мобильная версия не создаёт горизонтальную прокрутку и показывает результат', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await mockBackend(page)
  await page.goto('/')

  await expect
    .poll(() => page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth))
    .toBeLessThanOrEqual(0)

  await page.getByLabel('Адрес', { exact: true }).fill('Москва, Красная площадь, 1')
  await page.getByRole('button', { name: 'Найти координаты', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Адрес найден' })).toBeVisible()
  await expect(page.locator('.workspace .address-map .sweety-marker')).toHaveCount(1)
  await expect
    .poll(() => page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth))
    .toBeLessThanOrEqual(0)
  await expect(page.locator('.workspace')).toBeInViewport()
})

test('карточка ГАР на мобильной версии не создаёт горизонтальную прокрутку', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await mockBackend(page)
  await page.goto('/')

  await page.getByLabel('Адрес', { exact: true }).fill('г Москва, ул Тверская, д 7')
  await page.getByRole('button', { name: 'Проверить в ГАР', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Проверка по ГАР завершена' })).toBeVisible()
  await expect(page.locator('.gar-guid code')).toBeVisible()
  await expect
    .poll(() => page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth))
    .toBeLessThanOrEqual(0)
})

test('показывает дополнительные инструменты ГАР и ищет по кадастровому номеру', async ({
  page,
}) => {
  await mockBackend(page, {
    cadastral: () => ({
      body: { items: [garFixture.gar.candidates[0].object] },
    }),
  })
  await page.goto('/')

  await expect(page.getByRole('heading', { name: 'Работа с реестром ГАР' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Локальный индекс' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Инструменты ГАР' })).toBeVisible()

  await page.getByLabel('Кадастровый номер', { exact: true }).fill('77:01:0001005:1026')
  await page
    .locator('.gar-tool-card')
    .filter({ hasText: 'По кадастровому номеру' })
    .getByRole('button', { name: 'Найти объект', exact: true })
    .click()

  await expect(
    page
      .locator('.gar-tool-card')
      .filter({ hasText: 'По кадастровому номеру' })
      .locator('.gar-guid code'),
  ).toHaveText('cb983f95-4865-4320-bba0-ab6edc396ba5')
})

test('форма с подсказками ГАР выбирает адрес и проверяет его по кнопке', async ({ page }) => {
  await mockBackend(page, {
    hints: () => ({ body: garHintsFixture }),
  })
  await page.goto('/')

  const card = page.locator('.gar-autocomplete-card')
  const input = card.getByLabel('Адрес с подсказкой ГАР', { exact: true })
  await input.fill('Москва, Тверская')

  const listbox = card.getByRole('listbox', { name: 'Подсказки адресов ГАР' })
  await expect(listbox).toBeVisible()
  await listbox
    .getByRole('option', { name: /г. Москва, ул. Тверская, д. 7/ })
    .click()

  await expect(input).toHaveValue('г. Москва, ул. Тверская, д. 7')
  await expect(card).toContainText('Выбрано:')
  await card.getByRole('button', { name: 'Проверить выбранный адрес', exact: true }).click()

  await expect(
    card.getByRole('heading', { name: 'Проверка по ГАР/ФИАС', exact: true }),
  ).toBeVisible()
  await expect(card.locator('.gar-guid code')).toHaveText(
    'cb983f95-4865-4320-bba0-ab6edc396ba5',
  )
})

test('находит объекты почтовой связи по индексу и обновляет справочник Почты России', async ({
  page,
}) => {
  await mockBackend(page, {
    postalStatus: () => ({
      body: {
        enabled: true,
        recordCount: 61187,
        lastRefreshAt: '2026-12-20T08:45:00Z',
        lastRefreshSucceeded: true,
        lastRefreshError: null,
        sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
        refreshIntervalMinutes: 1440,
      },
    }),
    postalLookup: (index) => ({
      body: {
        index,
        referenceUpdatedAt: '2026-12-20T08:45:00Z',
        offices: [
          {
            index,
            opsName: 'МОСКВА 9',
            opsType: 'О',
            opsSubm: '125950',
            region: 'МОСКВА',
            autonom: null,
            area: null,
            city: null,
            city1: null,
            actDate: '2002-04-04',
            indexOld: null,
          },
        ],
      },
    }),
    postalRefresh: () => ({
      body: {
        enabled: true,
        recordCount: 62156,
        lastRefreshAt: '2026-12-20T09:00:00Z',
        lastRefreshSucceeded: true,
        lastRefreshError: null,
        sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
        refreshIntervalMinutes: 1440,
      },
    }),
  })
  await page.goto('/')

  const card = page.getByRole('article', { name: 'Поиск по почтовому индексу', exact: true })
  await expect(card).toBeVisible()
  await expect(card).toContainText(/Записей в справочнике: 61\s187/)

  const input = card.getByLabel('Почтовый индекс', { exact: true })
  await input.fill('125009')
  await card.getByRole('button', { name: 'Найти по индексу', exact: true }).click()

  await expect(card).toContainText('МОСКВА 9')
  await expect(card).toContainText('125950')
  await expect(card).toContainText('04.04.2002')
  await expect(card).toContainText(
    'Индекс относится к объектам почтовой связи и территории, а не к отдельному дому.',
  )

  await card.getByRole('button', { name: 'Обновить справочник', exact: true }).click()
  await expect(card).toContainText(/Записей в справочнике: 62\s156/)
})

test('обратное геокодирование показывает адрес, компоненты и расстояние по координатам', async ({
  page,
}) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  const section = page.getByRole('region', { name: 'Координаты → ближайший адрес' })
  await expect(section).toBeVisible()
  await expect(section.getByLabel('Широта', { exact: true })).toHaveValue('55.758339')
  await expect(section.getByLabel('Долгота', { exact: true })).toHaveValue('37.611010')
  await expect(section.locator('.sweety-marker')).toHaveCount(1)

  await section.getByRole('button', { name: 'Найти адрес по координатам', exact: true }).click()

  await expect(
    section.getByRole('heading', {
      name: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
      exact: true,
    }),
  ).toBeVisible()
  await expect(section).toContainText('≈ 87 м')
  await expect(section).toContainText('Центральный университет, 7, Тверская улица, Москва')
  await expect(section).toContainText('Nominatim · ID 431431981')
  await expect(section).toContainText('Тверской р-н')

  expect(calls.reverseRequests).toEqual([{ latitude: 55.758339, longitude: 37.61101 }])
})

test('обратное геокодирование запускается по клику на карту', async ({ page }) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  const section = page.getByRole('region', { name: 'Координаты → ближайший адрес' })
  const map = section.locator('.reverse-map-frame .address-map')
  await expect(map).toBeVisible()
  await map.scrollIntoViewIfNeeded()
  await expect(map.locator('.sweety-tile').first()).toBeAttached()
  const readZoom = async (): Promise<string> => {
    const src = await map.locator('.sweety-tile').first().getAttribute('src')
    const match = src?.match(/\/(\d+)\/\d+\/\d+\.png/)
    if (!match) {
      throw new Error(`Не удалось определить масштаб карты по адресу тайла: ${src ?? 'нет src'}.`)
    }
    return match[1]
  }
  const zoomBefore = await readZoom()
  const box = await map.boundingBox()
  if (!box) {
    throw new Error('Не удалось определить размеры карты обратного геокодирования.')
  }

  await page.mouse.click(box.x + box.width * 0.65, box.y + box.height * 0.6)

  await expect.poll(() => calls.reverseRequests.length).toBeGreaterThan(0)
  await expect(section.locator('.reverse-result')).toContainText('435678')
  await expect(section.locator('.reverse-result')).toContainText('Центральный университет')
  await expect(section.getByLabel('Широта', { exact: true })).not.toHaveValue('55.758339')
  expect(await readZoom()).toBe(zoomBefore)

  await section.getByRole('button', { name: 'Сбросить', exact: true }).click()
  await expect(section.getByLabel('Широта', { exact: true })).toHaveValue('')
  await expect(section.getByLabel('Долгота', { exact: true })).toHaveValue('')
  await expect(map.locator('.sweety-marker')).toHaveCount(0)
  await expect(section.locator('.reverse-result')).toHaveCount(0)
  expect(await readZoom()).toBe(zoomBefore)
})

test('строит маршрут по дорогам между точками А и Б и показывает линию OSRM на карте', async ({ page }) => {
  const calls = await mockBackend(page)
  await page.goto('/')

  const section = page.getByRole('region', { name: 'Маршрут по дорогам' })
  await expect(section).toBeVisible()
  await expect(section.getByLabel('Широта точки А', { exact: true })).toHaveValue('55.755800')
  await expect(section.getByLabel('Долгота точки А', { exact: true })).toHaveValue('37.617300')
  await expect(section.getByLabel('Широта точки Б', { exact: true })).toHaveValue('55.758339')
  await expect(section.getByLabel('Долгота точки Б', { exact: true })).toHaveValue('37.611010')
  await expect(section.locator('.route-map.sweety-container')).toBeVisible()
  await expect(section.locator('.route-map .sweety-marker')).toHaveCount(2)
  await expect(section.locator('.route-map .route-line')).toHaveCount(0)

  await section.getByRole('button', { name: 'Построить маршрут', exact: true }).click()

  await expect(
    section.getByRole('heading', { name: '1,78 км · 5 мин', exact: true }),
  ).toBeVisible()
  await expect(section).toContainText('OSRM · автомобиль')
  await expect(section).toContainText('Шаги маршрута (2)')
  await expect(section.locator('.route-map.sweety-container')).toBeVisible()
  await expect(section.locator('.route-map .route-line')).toHaveCount(1)
  await expect(section.locator('.route-map .sweety-marker')).toHaveCount(2)
  await expect(section.locator('.route-map .route-line')).toHaveAttribute('d', /M/)

  await section.getByRole('button', { name: 'Сбросить', exact: true }).click()
  await expect(section.getByLabel('Широта точки А', { exact: true })).toHaveValue('')
  await expect(section.getByLabel('Долгота точки Б', { exact: true })).toHaveValue('')
  await expect(section.locator('.route-map .sweety-marker')).toHaveCount(0)
  await expect(section.locator('.route-map .route-line')).toHaveCount(0)

  expect(calls.routeRequests).toEqual([
    {
      fromLatitude: 55.7558,
      fromLongitude: 37.6173,
      toLatitude: 55.758339,
      toLongitude: 37.61101,
    },
  ])
})

test('ставит точки А и Б кликом по карте', async ({ page }) => {
  await mockBackend(page)
  await page.goto('/')

  const section = page.getByRole('region', { name: 'Маршрут по дорогам' })
  const map = section.locator('.route-map.sweety-container')
  await map.scrollIntoViewIfNeeded()
  await expect(map.locator('.sweety-marker-icon-img')).toHaveCount(2)
  const readZoom = async (): Promise<string> => {
    const src = await map.locator('.sweety-tile').first().getAttribute('src')
    const match = src?.match(/\/(\d+)\/\d+\/\d+\.png/)
    if (!match) {
      throw new Error(`Не удалось определить масштаб карты по адресу тайла: ${src ?? 'нет src'}.`)
    }
    return match[1]
  }
  await expect(map.locator('.sweety-tile').first()).toBeAttached()
  const zoomBefore = await readZoom()
  const box = await map.boundingBox()
  if (!box) {
    throw new Error('Не удалось определить размеры карты маршрута.')
  }

  await page.mouse.click(box.x + box.width * 0.2, box.y + box.height * 0.25)

  const latitudeA = section.getByLabel('Широта точки А', { exact: true })
  const longitudeA = section.getByLabel('Долгота точки А', { exact: true })
  const latitudeB = section.getByLabel('Широта точки Б', { exact: true })
  await expect(latitudeA).not.toHaveValue('55.755800')
  await expect(longitudeA).not.toHaveValue('37.617300')
  await expect(latitudeB).toHaveValue('55.758339')
  expect(await readZoom()).toBe(zoomBefore)

  const nextBox = await map.boundingBox()
  if (!nextBox) {
    throw new Error('Не удалось определить размеры карты маршрута после первого клика.')
  }
  await page.mouse.click(
    nextBox.x + nextBox.width * 0.8,
    nextBox.y + nextBox.height * 0.75,
  )

  await expect(latitudeA).not.toHaveValue('')
  await expect(latitudeB).not.toHaveValue('55.758339')
  await expect(map.locator('.sweety-marker-icon-img')).toHaveCount(2)
  expect(await readZoom()).toBe(zoomBefore)
})

test('находит метеостанцию по SYNOP/WMO ID и показывает русское название', async ({ page }) => {
  const calls = await mockBackend(page, {
    weatherStatus: () => ({
      body: {
        stationCount: 16587,
        withRussianNameCount: 15528,
        withEnglishNameCount: 16558,
        withElevationCount: 16061,
        sources: [
          { source: 'f2re/MeteoStantions (GitHub)', count: 15433 },
          { source: 'meteomaps.ru', count: 1138 },
          { source: 'ЕСИМО / РИХМИ-ВДЦ', count: 16 },
        ],
      },
    }),
    weatherLookup: (wmoId) => ({
      body: {
        wmoId,
        stations: [weatherStationFixture],
      },
    }),
  })
  await page.goto('/')

  const section = page.getByRole('region', { name: 'Метеостанция по SYNOP / WMO ID' })
  await expect(section).toBeVisible()
  await expect(section).toContainText(
    /Станций в справочнике: 16\s587 · с русскими названиями: 15\s528/,
  )
  await expect(section.getByLabel('WMO ID метеостанции', { exact: true })).toHaveValue('27612')

  await section.getByRole('button', { name: 'Найти станцию', exact: true }).click()

  await expect(
    section.getByRole('heading', { name: 'Москва', exact: true }),
  ).toBeVisible()
  await expect(section).toContainText('Moscow')
  await expect(section).toContainText('Российская Федерация')
  await expect(section).toContainText('147 м')
  await expect(section).toContainText('WMO 27612')
  await expect(section).toContainText('Источник: f2re/MeteoStantions')
  expect(calls.weatherRequests).toEqual(['27612'])
})
