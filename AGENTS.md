# Backend development

Read [architecture](docs/architecture.md), [DI](docs/dependency-injection.md) and [testing](docs/testing.md).

- Keep business rules in Domain and Application. Keep HTTP concerns in Api and scheduling in Worker.
- Inject narrow interfaces for application behavior and external adapters. Keep implementations internal.
- Give every type its own file and keep interfaces apart from implementations, see [file layout](docs/architecture.md#file-layout).
- Use constructor injection or action injection for an MVC dependency used by only one endpoint.
- Register services in the module composition code. Keep service resolution out of business logic.
- Share the existing scoped unit of work and API key context. Preserve transaction and recovery guarantees.
- Keep public HTTP contracts and permissions compatible. Preserve the distinction between browser sessions and API keys.
- Reuse existing rules and contracts. Avoid wrappers around data, pure functions and framework abstractions.
- Test new behavior. Run the architecture checks and full regression suite before integrating changes.

## Границы проекта для всех ИИ-агентов

- Работайте только внутри `E:\Projects\VoiceCloning\code`. Это правило распространяется на всех агентов, автоматизации, вспомогательные скрипты и делегированную работу.
- Без предварительного явного разрешения пользователя не просматривайте, не ищите, не копируйте, не создавайте, не изменяйте, не перемещайте и не удаляйте файлы и каталоги за пределами этой папки. Это касается и корня диска, и временных каталогов системы. Техническая возможность доступа не означает разрешения.
- Отчёты и журналы сохраняйте в `audit/<проект>/` внутри указанного корня. Временные копии и служебные файлы создавайте внутри проекта в отдельной папке задачи. Не добавляйте их в коммиты с исходным кодом.
- Перед файловыми операциями проверяйте абсолютные пути источника и назначения с учётом `..`, символических ссылок и junction. Не обходите границу через ссылки, другие процессы или инструменты. При удалении затрагивайте только проверенные собственные артефакты задачи.
- Если работа требует выхода за границу, остановите зависимое действие. Сначала назовите пользователю точный путь, операцию и причину. Получите явное разрешение именно на эту операцию. Разовое разрешение не меняет границ проекта.
