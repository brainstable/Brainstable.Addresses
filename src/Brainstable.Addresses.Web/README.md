# Brainstable.Addresses.Web

Веб-интерфейс для нормализации российских адресов, проверки по ГАР/ФИАС и поиска координат.
Построен на **React 19 + TypeScript + Vite**, карта — на **Sweety** от Brainstable.

## Возможности

- Ввод адреса в свободной форме, примеры адресов и счётчик символов.
- Автодополнение при вводе от трёх символов: до шести подсказок официального API ФИАС,
  выбор подставляет полный адрес в поле.
- Три действия: локальная нормализация, проверка по ГАР через официальный API ФИАС и
  геокодирование через API.
- Выбор минимальной точности геокодирования: любая, не ниже населённого пункта, не ниже улицы
  или только дом.
- Карточка результата: нормализованный адрес, компоненты, предупреждения с кодами, исходный
  запрос.
- Карточка ГАР/ФИАС: статус `exact` / `partial` / `ambiguous` / `notFound`, полное наименование
  объекта, GUID с копированием, ID в ГАР, уровень, актуальность, почтовый индекс, кадастровый
  номер, федеральный округ, КЛАДР, оценка совпадения и иерархия адреса. При `ambiguous` можно
  выбрать кандидата. В иерархии показываются КЛАДР и исторические названия, а дополнительные
  реквизиты (коды ИФНС, ОКАТО, ОКТМО, бюджетный ОКТМО и признаки) раскрываются в отдельном блоке.
- Карта Sweety: маркер, попап с координатами, масштабирование, атрибуция OpenStreetMap и Sweety,
  ссылка «Открыть в OpenStreetMap».
- Координаты с копированием в буфер обмена, точность и пояснение к ней, адрес из Nominatim.
- История последних шести запросов в `localStorage` (`brainstable.addresses.history.v1`):
  восстановление результата без повторного запроса, очистка, сохранение между перезагрузками.
  Сохраняются все три вида запросов, включая проверку по ГАР.
- Обработка ошибок API в формате Problem Details: заголовок, подробность, код, `traceId`,
  ошибки полей, повтор запроса.
- Адаптивная вёрстка для компьютеров, планшетов и телефонов, доступные подписи и состояния
  загрузки.

## Требования

- Node.js 20.19+ и npm (проверено на Node.js 24.14 и npm 11.9).
- Исходники Sweety в `../../vendor/sweety` — git-сабмодуль, закреплённый на `v0.2.1`.
  Если каталог пуст, из корня репозитория выполните:

  ```bash
  git submodule update --init --recursive
  ```

- Для режима разработки — запущенный API на `http://localhost:5187`
  (см. [корневой README](../../README.md)).

## Разработка

```powershell
npm install
npm run dev
```

Интерфейс откроется на `http://localhost:5173/`. Vite проксирует на API:

| Путь | Назначение |
|---|---|
| `/api/*` | REST API |
| `/health` | Проверка состояния API |
| `/openapi/*` | OpenAPI-спецификация |
| `/docs` | Документация Scalar |

Адрес API для прокси по умолчанию — `http://localhost:5187`. Его можно переопределить:

```powershell
$env:VITE_API_PROXY_TARGET = "http://localhost:6000"
npm run dev
```

## Production-сборка

```powershell
npm run build
```

`tsc -b` проверяет типы, затем Vite собирает SPA в
`../Brainstable.Addresses.Api/wwwroot`. После этого ASP.NET Core API раздаёт интерфейс
по адресу `http://localhost:5187/` вместе с REST API, `/docs` и `/health`.

Каталог `wwwroot` генерируется и не коммитится. Перед `dotnet publish` его нужно собрать
заново. Для предпросмотра production-сборки без ASP.NET Core можно использовать
`npm run preview` (`http://localhost:4173/`): прокси на API настроен и для preview.

### Переменные окружения

| Переменная | По умолчанию | Назначение |
|---|---|---|
| `VITE_API_PROXY_TARGET` | `http://localhost:5187` | Куда Vite dev/preview-сервер проксирует `/api`, `/health`, `/docs`, `/openapi` |
| `VITE_API_BASE_URL` | пусто (same-origin) | Базовый URL API для браузера, если фронтенд раздаётся отдельно от API |

При отдельном размещении фронтенда и API включите CORS на API или используйте общий reverse
proxy: встроенной CORS-политики у API нет. Для штатной сборки оба варианта не нужны —
Vite собирает статику в `wwwroot` API.

## Карта на Sweety

Sweety — модульная JavaScript-библиотека интерактивных карт Brainstable:
[github.com/brainstable/Sweety](https://github.com/brainstable/Sweety), лицензия MIT.
В проекте используется версия `0.2.1` (коммит
`690578eaa56dae66ece1362fcd711bf4151e0bb6`), подключённая git-сабмодулем в
`vendor/sweety`.

Публикации в npm-реестре у библиотеки пока нет, а пакет из GitHub не содержит собранного
`dist`. Поэтому:

- `vite.config.ts` разрешает импорт `sweety-map` на `vendor/sweety/src/index.js`;
- версия для `__SWEETY_VERSION__` читается из `vendor/sweety/package.json`;
- стили Sweety подключаются самим `src/index.js` и дополняются правилами в `src/App.css`;
- TypeScript-декларации для используемых классов лежат в `src/types/sweety-map.d.ts`.

Компонент `src/components/AddressMap.tsx` использует `Map`, `TileLayer`, `Marker`, `Icon`.
Маркер — собственная SVG-иконка, попап с координатами собирается через DOM API. Тайлы по
умолчанию загружаются с `https://tile.openstreetmap.org/{z}/{x}/{y}.png`; контрол атрибуции
показывает OpenStreetMap и Sweety.

## Скрипты

| Команда | Действие |
|---|---|
| `npm run dev` | Dev-сервер Vite с HMR и прокси на API |
| `npm run build` | Проверка типов и сборка в `wwwroot` API |
| `npm run preview` | Предпросмотр production-сборки на `http://localhost:4173/` |
| `npm run lint` | ESLint по исходникам, тестам и конфигурации |
| `npm test` | Vitest: 34 модульных и компонентных теста |
| `npm run test:watch` | Vitest в режиме наблюдения |
| `npm run test:e2e` | Playwright: 9 E2E-сценариев в браузере |

## Структура

```text
src/
├─ api/
│  ├─ client.ts                 # fetch-клиент, ApiError, Problem Details
│  ├─ client.test.ts
│  └─ types.ts                  # контракты API и UI-типы
├─ components/
│  ├─ AddressForm.tsx           # форма, примеры, подсказки ГАР, выбор точности, кнопки
│  ├─ AddressResult.tsx         # карточка нормализации/проверки ГАР/геокодирования
│  ├─ GarMatchCard.tsx          # статус ГАР, GUID, иерархия, реквизиты, выбор кандидата
│  ├─ AddressMap.tsx            # карта на Sweety
│  ├─ GeocodePanel.tsx          # координаты, точность, провайдер, ссылка OSM
│  ├─ ComponentsGrid.tsx        # компоненты адреса
│  ├─ WarningsList.tsx          # предупреждения с кодами
│  ├─ HistoryList.tsx           # недавние запросы
│  ├─ ErrorPanel.tsx            # ошибки API и повтор
│  ├─ MapPlaceholder.tsx       # заглушка карты по состояниям
│  ├─ EmptyState.tsx, LoadingCard.tsx, StatusBadge.tsx, CopyButton.tsx
│  └─ *.test.tsx
├─ hooks/
│  ├─ useApiHealth.ts           # статус API
│  ├─ useRecentRequests.ts      # история в localStorage
│  ├─ useRecentRequests.test.ts
│  └─ useCopyToClipboard.ts
├─ utils/labels.ts              # подписи точности, форматирование, ссылка OSM
├─ types/                       # ViewResult и декларации Sweety
├─ test/                        # setup Vitest и фикстуры API
├─ App.tsx                      # состояние запроса, форма, результаты, история
├─ App.test.tsx
├─ App.css, index.css
└─ main.tsx
e2e/addresses.spec.ts           # Playwright-сценарии
public/favicon.svg
playwright.config.ts
vite.config.ts                  # прокси, Sweety-alias, Vitest, outDir
```

## Тесты

```powershell
npm test
npm run test:e2e
```

- Vitest запускается в `jsdom`, подменяет `fetch` и проверяет клиент API, историю, компоненты,
  состояния загрузки/ошибки, проверку по ГАР, выбор кандидата, автодополнение, расширенные
  реквизиты и карту Sweety (создание, маркер, попап, обновление, удаление).
- Playwright-тесты перехватывают запросы к API, `/health` и тайлам карты, поэтому не зависят от
  запущенного API и сети. Если Vite уже запущен на `http://127.0.0.1:5173`, он переиспользуется;
  иначе Playwright запустит его сам.
- В локальной среде Playwright использует установленный Google Chrome. Задать другой канал
  можно переменной `PLAYWRIGHT_CHANNEL` (например, `msedge`). В CI конфигурация переключается
  на браузер Playwright: перед запуском выполните `npx playwright install chromium`.

## Ограничения

- История запросов хранится только в текущем браузере и не синхронизируется с сервером.
- Отдельных маршрутов SPA нет: интерфейс — одна страница, глубокие ссылки не поддерживаются.
- При недоступном API интерфейс остаётся открытым, показывает статус «API недоступен» и
  предлагает повторить запрос.
- Публичные тайлы OpenStreetMap рассчитаны на умеренную нагрузку; для production-нагрузки
  используйте собственный tile-сервер или разрешённого провайдера.
- Проверка по ГАР обращается к официальному публичному API ФИАС через backend и зависит от его
  доступности. ГАР подтверждает адрес и GUID, но не даёт координаты; они запрашиваются отдельно
  через Nominatim.
- Локальный SQLite-индекс и журнал изменений ГАР доступны через REST API; отдельного экрана
  для них в веб-интерфейсе пока нет. Подсказки ГАР не кэшируются и запрашиваются после паузы
  при вводе.
