# CrossApp

Навчальний .NET-проєкт із предметною областю замовлень:
`Customer`, `Product`, `Order`, `OrderLine`.

## Структура

- `src/Core` — доменна модель, DTO, імпортери, сервіси та сховища;
- `src/Infrastructure` — шар доступу до даних на EF Core: `AppDbContext`, persistence-моделі (`OrderRow`, `OrderLineRow`), `EfOrderStore`, міграції;
- `src/Cli` — консольний запуск і конфігурація;
- `src/Api` — Minimal API HTTP-сервіс (CRUD, валідація через FluentValidation, Scalar/OpenAPI, DI, CORS);
- `src/Web` — клієнтський Blazor-застосунок (InteractiveServer, сторінки списку та редагування замовлень з динамічними рядками, типізований `OrdersApiClient`);
- `src/Contracts` — спільні контракти API (DTO, запити, моделі помилок ProblemDetails);
- `tests/Core.Tests` — unit-тести доменного шару та архітектурні вартові;
- `tests/Api.Tests` — інтеграційні тести API на `WebApplicationFactory`;
- `data` — локальні дані (у тому числі `data/app.db` для Docker-тому), які не додаються до git.

## Запуск у Docker

Контейнеризація `src/Api` реалізована через multi-stage `Dockerfile` (фінальний образ на базі `mcr.microsoft.com/dotnet/aspnet:10.0`) та `docker-compose.yml` зі збереженням SQLite-бази у bind mount томі `./data:/app/data`.

### Основні команди

```bash
# Зібрати образ і запустити контейнер (з прапорцем -d — у фоні)
docker compose up --build
docker compose up --build -d

# Переглянути стан сервісів та логи
docker compose ps
docker compose logs -f api

# Зупинити та видалити контейнер (дані в ./data/app.db зберігаються)
docker compose down

# Зупинити та видалити також named volumes (якщо вони використовуються)
docker compose down -v
```

### Адреса API з хоста та перевірка

- **Health check:** `http://localhost:8080/health` (повертає `200 OK` і `{"status":"ok"}`)
- **CRUD замовлень:** `http://localhost:8080/api/orders`
- **Scalar / OpenAPI:** за замовчуванням у `docker-compose.yml` задано `ASPNETCORE_ENVIRONMENT=Production`, тому Scalar UI вимкнений. Для локального перегляду Scalar у контейнері тимчасово змініть `ASPNETCORE_ENVIRONMENT=Development` (тоді буде доступний на `http://localhost:8080/scalar/v1`).

### Міграції та конфігурація

- **Міграції EF Core:** застосовуються автоматично під час старту застосунку в `src/Api/Program.cs` (`Database.Migrate()`), тому додаткових ручних команд усередині контейнера виконувати не потрібно.
- **Конфігурація середовища:** порт (`ASPNETCORE_URLS=http://+:8080`) та рядок підключення (`ConnectionStrings__AppDb=Data Source=/app/data/app.db`) передаються через `environment` у `docker-compose.yml` без змін у коді чи `appsettings.json`.

### Якщо порт 8080 зайнятий

Змініть ліву частину зіставлення портів у `docker-compose.yml` (наприклад, на `8081:8080`) без перезбирання коду:

```yaml
ports:
  - "8081:8080"
```

Після цього API буде доступний на `http://localhost:8081`.

### Підключення Blazor-клієнта (`src/Web`) до контейнера

Щоб `src/Web` (з лабораторної 12) звертався до API у контейнері, задайте базову адресу в `src/Web/appsettings.json` (або через змінну середовища `Api__BaseUrl`):

```json
"Api": {
  "BaseUrl": "http://localhost:8080"
}
```

## Архітектура та напрямок залежностей (Лабораторна 13)

Проєкт побудовано за принципами чистої/багатошарової архітектури, де залежності спрямовані всередину до доменної моделі:

```
  src/Web (Blazor)      src/Cli
         │                 │
         ▼                 │
   src/Contracts           │
         │                 │
         ▼                 ▼
      src/Api  ───▶   src/Core (Домен, абстракції сховищ, бізнес-правила)
         │                 ▲
         ▼                 │
src/Infrastructure  ───────┘ (EF Core, AppDbContext, міграції)

tests/Core.Tests  ───▶  src/Core
tests/Api.Tests   ───▶  src/Api
```

- **`Core`** нічого з наших проєктів не використовує і не має зовнішніх технологічних залежностей (не посилається на EF Core, ASP.NET Core чи HTTP).
- **`Infrastructure -> Core`**: реалізує абстракції Core (`EfOrderStore`), містить `AppDbContext`, persistence-моделі та міграції SQLite.
- **`Api -> Core, Infrastructure, Contracts`**: точка композиції застосунку, склеює інтерфейси з реалізаціями в DI, реєструє Minimal API ендпоінти, валідацію та обробку помилок у форматі `ProblemDetails`.
- **`Cli -> Core`**: консольний інтерфейс користувача.
- **`Web -> Contracts`**: клієнтський Blazor UI, який залежить лише від HTTP-контракту та моделей відповідей, не маючи посилання на `Api` чи `Infrastructure`.
- **`Core.Tests -> Core`**: модульні тести доменної логіки та тест-вартовий ізоляції Core від зовнішніх пакетів.
- **`Api.Tests -> Api`**: інтеграційні тести endpoint-ів API на базі `WebApplicationFactory`.

**Приклад інверсії залежностей:**  
Доменний шар `Core` оголошує інтерфейс `IOrderStore`, не маючи жодного уявлення про реляційні БД або SQL. Конкретна реалізація `EfOrderStore` знаходиться у зовнішньому шарі `Infrastructure`. Проєкт `Api` поєднує їх у DI-контейнері:
```csharp
builder.Services.AddScoped<IOrderStore, EfOrderStore>();
```
За такої структури заміна сховища даних не вимагає жодних змін у доменному шарі.

## Blazor-клієнт до власного API (Лабораторна 12)

Вебклієнт реалізовано за допомогою **Blazor Web App** у режимі **Interactive Server** (`@rendermode InteractiveServer`).

### Де виконується код
- C#-код компонентів виконується на стороні сервера `src/Web`.
- Оновлення інтерфейсу передаються до браузера через постійне з'єднання SignalR (WebSocket).
- Звернення до `src/Api` здійснюються через типізований `HttpClient` між серверами (`Web` ➔ `Api`).

### Конфігурація та адреси

У коді `.razor` та `.cs` відсутні жорстко зашиті адреси:
- **Базова адреса API** задається у `src/Web/appsettings.json`:
  ```json
  "Api": {
    "BaseUrl": "http://localhost:5080"
  }
  ```
- **CORS-політика в API** налаштовується у `src/Api/appsettings.json`:
  ```json
  "Cors": {
    "WebOrigin": "http://localhost:5090"
  }
  ```
  *Пояснення ролі CORS:* Політика CORS потрібна для захисту від несанкціонованих міжджерельних запитів із браузера (наприклад, у разі використання Blazor WebAssembly або викликів через `fetch`). У режимі `InteractiveServer` запити робить сам бекенд `Web`, тому браузерний CORS їх не блокує, проте наявність політики в `Api` гарантує можливість підключення клієнтів із будь-яким origin.

### Порядок одночасного запуску

Потрібно запустити два незалежні процеси у різних терміналах:

**Термінал 1 (API - порт 5080):**
```powershell
dotnet run --project src\Api --urls http://localhost:5080
```

**Термінал 2 (Web - порт 5090):**
```powershell
dotnet run --project src\Web --urls http://localhost:5090
```

### Реалізовані маршрути UI:
- `/orders` — таблиця замовлень: ID, клієнт, дата, статус, кількість позицій, розрахована сума; стан завантаження, порожнього списку та банер помилки, якщо `Api` вимкнено.
- `/orders/new` — форма створення замовлення з підтримкою динамічного додавання та видалення рядків товарів.
- `/orders/{id}` — форма редагування замовлення (PUT) з перевіркою `404 Not Found`.
- **Валідація та помилки:** локальна клієнтська валідація через DataAnnotations, а також коректне відображення відповідей сервера:
  - `400 Bad Request` — список помилок валідації із прив'язкою до полів;
  - `409 Conflict` — окреме повідомлення про доменний конфлікт (наприклад, у разі повтору товару в замовленні);
  - відсутність з'єднання — повідомлення про недоступність `Api`.

### Додаткові завдання (Лабораторна 12)

#### Shared Contracts (`src/Contracts`)

Спільні DTO між `Api` та `Web` винесено в окремий classlib `src/Contracts`, який посилається на `src/Core` і не знає про EF Core або HTTP:

```
Web  ──┐
       ├──▶  Contracts  ──▶  Core
Api  ──┘
```

Пакети у `Contracts`: `OrderDto`, `PagedResult<T>`, `SaveOrderRequest`, `SaveOrderLineRequest`, `ApiResult`, `ValidationProblemResponse`, `OrderMappingExtensions`.  
`Web` та `Api` **не** мають прямої залежності один від одного.

#### Пошук і сортування на стороні API

`GET /api/orders` приймає додаткові query-параметри:

| Параметр   | Тип    | Опис |
|------------|--------|------|
| `search`   | string | Фільтрує за ID замовлення або ID клієнта (підрядок, без урахування регістру) |
| `sortBy`   | string | Поле сортування: `id`, `customer`, `date`, `status`, `total` |
| `desc`     | bool   | `true` — сортування за спаданням |

Приклад:
```bash
curl "http://localhost:5080/api/orders?search=C-001&sortBy=date&desc=true&page=1&pageSize=10"
```

У Blazor-сторінці `/orders` заголовки таблиці є клікабельними: повторний клік перемикає напрямок (`▲`/`▼`), пошук відбувається при натисканні Enter або кнопки «Пошук».

#### Зміна статусу замовлення

Окремі ендпоінти для зміни статусу:

```bash
# Підтвердити замовлення
curl -i -X POST http://localhost:5080/api/orders/O-001/confirm

# Скасувати замовлення
curl -i -X POST http://localhost:5080/api/orders/O-001/cancel
```

У таблиці замовлень поруч з кнопками «Редагувати» та «Видалити» відображаються кнопки «Підтвердити» / «Скасувати» відповідно до поточного статусу.

#### CancellationToken при навігації

Обидві сторінки (`Orders.razor`, `OrderEdit.razor`) реалізують `IDisposable`.  
При навігації геть компонент викликає `cts.Cancel()`, що скасовує незавершені HTTP-запити до `Api` — без зайвих запитів після відходу зі сторінки.

```csharp
// OrdersApiClient — усі методи приймають CancellationToken
Task<PagedResult<OrderDto>> ListAsync(..., CancellationToken ct = default);
Task ConfirmAsync(string id, CancellationToken ct = default);
Task CancelAsync(string id, CancellationToken ct = default);
Task DeleteAsync(string id, CancellationToken ct = default);
```

---

## База даних SQLite та Entity Framework Core (Лабораторна 11)

Зберігання замовлень реалізовано через Entity Framework Core та SQLite. Доменні сутності не залежать від EF Core; мапінг здійснюється між доменними класами та persistence-моделями `OrderRow` і `OrderLineRow` (зв'язок 1:N з каскадним видаленням).

### Рядок підключення (`ConnectionStrings:AppDb`)

За замовчуванням конфігурація задається у `src/Api/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "AppDb": "Data Source=data/app.db"
  }
}
```
Відносний шлях автоматично перетворюється в абсолютний відносно `ContentRootPath` проєкту `Api`, а каталог для файлу бази (`data/`) створюється автоматично.

За потреби рядок підключення можна перекрити через User Secrets (для `src/Api`):
```powershell
dotnet user-secrets init --project src\Api
dotnet user-secrets set "ConnectionStrings:AppDb" "Data Source=data/app.db" --project src\Api
```

### Команди міграцій EF Core

Усі команди виконуються з кореня репозиторію із зазначенням проєкту інфраструктури (`--project src\Infrastructure`) та точки входу API (`--startup-project src\Api`):

1. **Створення нової міграції:**
   ```powershell
   dotnet ef migrations add <НазваМіграції> --project src\Infrastructure --startup-project src\Api
   ```
   *(Наприклад: `dotnet ef migrations add InitialCreate --project src\Infrastructure --startup-project src\Api`)*

2. **Застосування міграцій до бази даних:**
   ```powershell
   dotnet ef database update --project src\Infrastructure --startup-project src\Api
   ```

3. **Перегляд списку міграцій:**
   ```powershell
   dotnet ef migrations list --project src\Infrastructure --startup-project src\Api
   ```

4. **Видалення останньої міграції** (до застосування):
   ```powershell
   dotnet ef migrations remove --project src\Infrastructure --startup-project src\Api
   ```

5. **Генерація SQL-скрипта міграцій:**
   ```powershell
   dotnet ef migrations script --project src\Infrastructure --startup-project src\Api
   ```

### Як скинути базу даних (Reset DB)

- **Спосіб 1 — командами dotnet-ef:**
  ```powershell
  dotnet ef database drop --project src\Infrastructure --startup-project src\Api --force
  dotnet ef database update --project src\Infrastructure --startup-project src\Api
  ```

- **Спосіб 2 — ручне видалення файлу:**
  Видаліть файл `src/Api/data/app.db` (а також супутні `app.db-shm`, `app.db-wal`, якщо вони існують), після чого застосуйте міграції:
  ```powershell
  dotnet ef database update --project src\Infrastructure --startup-project src\Api
  ```
  *(Або просто запустіть `Api` у режимі Development — міграції застосуються автоматично під час старту)*.

## Запуск HTTP API (Minimal API)

### Запуск сервера
Сервер Minimal API налаштований на порт `5080`:

```powershell
dotnet run --project src\Api --urls http://localhost:5080
```

Або використовуючи профіль запуску:
```powershell
dotnet run --project src\Api
```

### Документація та OpenAPI (Development)
- **OpenAPI v1 JSON**: [http://localhost:5080/openapi/v1.json](http://localhost:5080/openapi/v1.json)
- **Scalar UI**: [http://localhost:5080/scalar/v1](http://localhost:5080/scalar/v1)

### Приклади запитів через curl

1. Отримання списку замовлень із пагінацією та пошуком (GET):
```bash
curl -i "http://localhost:5080/api/orders?page=1&pageSize=5&search=Клавіатура"
```
*Повертає `{ "items": [...], "total": 18 }`.*

2. Створення нового замовлення (POST):
```bash
curl -i -X POST http://localhost:5080/api/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"C-001","lines":[{"productId":"P-001","name":"Клавіатура","price":850,"quantity":2}]}'
```
*Повертає `HTTP/1.1 201 Created` із заголовком `Location: /api/orders/{id}`.*

3. Отримання замовлення за ідентифікатором (GET):
```bash
curl -i http://localhost:5080/api/orders/O-001
```

4. Отримання загальної вартості замовлення (GET /{id}/total):
```bash
curl -i http://localhost:5080/api/orders/O-001/total
```

5. Повне оновлення замовлення (PUT):
```bash
curl -i -X PUT http://localhost:5080/api/orders/O-001 \
  -H "Content-Type: application/json" \
  -d '{"customer":"C-001","lines":[{"productId":"P-004","name":"USB-кабель","price":200,"quantity":3}]}'
```

6. Видалення замовлення (DELETE):
```bash
curl -i -X DELETE http://localhost:5080/api/orders/O-001
```
*Повертає `HTTP/1.1 204 No Content`.*

7. Перевірка видаленого ресурсу (GET після DELETE):
```bash
curl -i http://localhost:5080/api/orders/O-001
```
*Повертає `HTTP/1.1 404 Not Found`.*

8. Помилка валідації вхідних даних (POST з помилками валідації FluentValidation):
```bash
curl -i -X POST http://localhost:5080/api/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"","lines":[]}'
```
*Повертає `HTTP/1.1 400 Bad Request` у форматі ProblemDetails (RFC 9457) зі словником помилок у полі `errors`.*

9. Доменний конфлікт (POST з дубльованим товаром у рядках):
```bash
curl -i -X POST http://localhost:5080/api/orders \
  -H "Content-Type: application/json" \
  -d '{"customer":"C-001","lines":[{"productId":"P-001","name":"A","price":100,"quantity":1},{"productId":"P-001","name":"B","price":100,"quantity":1}]}'
```
*Повертає `HTTP/1.1 409 Conflict` через `DomainExceptionHandler`.*

## Порядок завантаження конфігурацій:

1. `src/Cli/appsettings.json`;
2. `appsettings.{Environment}.json`;
3. user-secrets;
4. змінні середовища з префіксом `CROSSAPP_`;
5. аргументи командного рядка.

Основні параметри:

```json
{
  "EnvironmentName": "Development",
  "Storage": {
    "DataPath": "data",
    "FileName": "orders.json",
    "Format": "json"
  },
  "Orders": {
    "Currency": "UAH"
  }
}
```

`FileOrderStore` читає та записує `OrderDto` у JSON. Перед заміною
`orders.json` він записує дані у `orders.json.tmp`, а потім виконує
атомарний `File.Move(..., overwrite: true)`. Сховище реалізує `IDisposable`
і видаляє тимчасовий файл, якщо він залишився після помилки.

Доступні формати `json` і `csv`. У CSV кожен рядок відповідає одному рядку
замовлення та містить `orderId`, `customerId`, `status`, `productId`, `name`,
`price` і `quantity`.

## Запуск

Із кореня репозиторію:

```powershell
dotnet run --project src\Cli --framework net10.0
```

Або для .NET 8:

```powershell
dotnet run --project src\Cli --framework net8.0
```

Власний шлях до даних:

```powershell
dotnet run --project src\Cli --framework net10.0 -- `
  --data-path C:\Temp\crossapp-data
```

`--data-path` і `CROSSAPP_Storage__DataPath` вказують на папку. У ній
автоматично створюється `data\orders.json` (або ім'я з `Storage:FileName`).
Якщо параметри не задані, використовується debug-сховище
`data\orders.json`. `--data-path` має пріоритет над змінною середовища.

Вибір CSV через аргумент командного рядка:

```powershell
dotnet run --project src\Cli --framework net10.0 -- --Storage:Format=csv --Storage:FileName=orders.csv
```

Вибір CSV через змінну середовища:

```powershell
$env:CROSSAPP_Storage__Format = "csv"
dotnet run --project src\Cli --framework net10.0
Remove-Item Env:CROSSAPP_Storage__Format
```

Імпорт і експорт підтримують обидва формати. Формат вхідного або вихідного
файлу визначається його розширенням:

```powershell
# Повністю замінити поточне сховище даними з CSV
dotnet run --project src\Cli --framework net10.0 -- `
  --import C:\Temp\orders.csv

# Повністю перезаписати інший файл поточним сховищем
dotnet run --project src\Cli --framework net10.0 -- `
  --export C:\Temp\orders.json
```

Під час імпорту джерело спочатку повністю читається та перевіряється.
Після успішної перевірки його вміст атомарно замінює активне сховище.
Під час експорту цільовий файл також повністю перезаписується атомарно.

Для імпорту CSV у JSON можна поєднати операцію з конфігурацією основного
сховища:

```powershell
dotnet run --project src\Cli --framework net10.0 -- `
  --Storage:Format=json `
  --Storage:FileName=orders.json `
  --import C:\Temp\orders.csv
```

Еквівалентний PowerShell override:

```powershell
$env:CROSSAPP_Storage__DataPath = "C:\Temp\crossapp-data"
dotnet run --project src\Cli --framework net10.0
Remove-Item Env:CROSSAPP_Storage__DataPath
```

Валюта замовлень задається ключем `Orders:Currency`:

```powershell
$env:CROSSAPP_Orders__Currency = "UAH"
dotnet run --project src\Cli --framework net10.0
Remove-Item Env:CROSSAPP_Orders__Currency
```

Або через command-line:

```powershell
dotnet run --project src\Cli --framework net10.0 -- --Orders:Currency=USD
```

Для bash:

```bash
CROSSAPP_Storage__DataPath=/tmp/crossapp-data \
  dotnet run --project src/Cli --framework net10.0
```

Legacy-форма для шляху також підтримується:

```powershell
$env:CROSSAPP_DATA_PATH = "C:\Temp\crossapp-data"
dotnet run --project src\Cli --framework net10.0
Remove-Item Env:CROSSAPP_DATA_PATH
```

## Secret

Secret не зберігається в `appsettings.json` або `.env`. Він читається з
user-secrets або environment variable:

```powershell
dotnet user-secrets set "Integration:ApiKey" "<локальне-значення>" --project src\Cli
$env:CROSSAPP_Integration__ApiKey = "<локальне-значення>"
```

Застосунок виводить лише факт наявності secret і його довжину, але не саме
значення.

## Перевірка

```powershell
dotnet build CrossApp.sln
dotnet test
```

## Публікація

Framework-dependent:

```powershell
dotnet publish src\Cli -c Release -r win-x64 --self-contained false
```

Self-contained:

```powershell
dotnet publish src\Cli -c Release -r win-x64 --self-contained true
```
