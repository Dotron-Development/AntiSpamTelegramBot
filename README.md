# Telegram Anti-Spam Bot

Moderates Telegram groups with Azure AI and provides a Telegram Mini App for reviewing spam. In linked discussion groups, the bot indexes channel posts for search. `@BotName` invokes the mention agent; during cooldown, the bot replies with the remaining wait without calling AI or restarting the timer.

## Deploy to Azure

1. **Telegram:** Create separate `dev` and `prod` bots in BotFather. Add them to their groups and let them receive messages, delete spam, and restrict members. Generate a separate webhook secret for each bot.
2. **Azure:** Prepare a Terraform state storage account with separate `dev` and `prod` containers and a self-hosted Linux x64 GitHub Actions runner with Bash, Azure CLI, and access to the required network and storage. Grant the deployment identity access to Terraform state and permission to provision Azure resources, role assignments, Key Vault entries, and storage tables. Check Azure AI model availability and quota in the target region.
3. **GitHub:** Create `dev`, `ppr`, and `prod` environments. Restrict `ppr` and `prod` to `main`, require reviewers, and disable approval bypass. Leave `dev` without required reviewers for automatic deployments.
4. **Terraform:** Review the [environment settings](src/infrastructure/environments/). Set the runner network, non-overlapping address ranges, bot name, AI deployments, and public access policy. If using Private Link, runners on the same VNet must share the Key Vault and Table Storage private DNS zones in the runner resource group. Keep those zones and VNet links outside individual environment states.

| GitHub setting | Values |
| --- | --- |
| Azure secrets | `ARM_TENANT_ID`, `ARM_SUBSCRIPTION_ID`, `ARM_CLIENT_ID`, `AZ_OWNER_OBJECT_ID` (Key Vault administrator object ID) |
| Telegram secrets | `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_SECRET_HEADER` |
| Terraform variables | `AZ_TERRAFORM_BACKEND_STORAGEACCOUNT`, `AZ_TERRAFORM_BACKEND_RESOURCEGROUP` |
| Optional review variable | `REVIEW_FRONTEND_ORIGINS` (JSON array of exact additional origins) |

Pushing to `main` deploys `dev`; you can also run [release dev](.github/workflows/release-dev.yaml) manually. Review the Terraform plan before approving Apply and restrict access to plan artifacts, which may contain sensitive data. After deployment, verify Telegram webhook delivery, Mini App access, and runner endpoint cleanup. Deploy production manually via [release prod](.github/workflows/release-prod.yaml). Use [destroy-ci](.github/workflows/destroy-ci.yaml) only with `dev` for routine cleanup; it deletes the environment's infrastructure and data.

## Review Mini App

Set `review_telegram_moderator_ids` in the [environment settings](src/infrastructure/environments/) using Telegram **user IDs**, not chat IDs or usernames. Set the bot's menu button in BotFather to the HTTPS `review_static_web_app_url` Terraform output. Follow the [Telegram Mini App guide](docs/telegram-mini-app.md) for migration and access checks.

## Run locally

Use .NET 11, Azure Functions Core Tools v4 with .NET 11 isolated-worker support, Azure CLI, and Node.js 24 LTS. Sign in with `az login` for Azure AI and storage access. In an ignored `local.settings.json` in the Functions project, set `FUNCTIONS_WORKER_RUNTIME` to `dotnet-isolated`, configure `AzureWebJobsStorage`, and supply the dev bot settings (`TelegramBotConfiguration`), Azure AI endpoint and deployments (`OpenAiServicesConfiguration`), and table storage URL (`AzureTablesConfiguration`). Keep credentials out of Git.

```powershell
Set-Location src\bot\TelegramAntiSpamBot.Functions
func start --cors http://localhost:5173
```

For frontend setup, see the [web setup guide](src/web/README.md). An actual Telegram launch needs a reachable HTTPS frontend and a test bot. Testing webhook delivery locally requires public HTTPS and replaces the bot's current webhook; use only a dev bot.

## Search and archive import

Use **Search snapshots** in the Mini App to rebuild a snapshot for an indexed channel. To import a Telegram Desktop channel HTML export, pass the source channel's numeric ID, not the discussion group's ID. The default is a dry run:

```powershell
dotnet run --project .\tools\ChannelArchiveImport -- 'C:\path\to\ChatExport' '-1001234567890'
```

To send a small test batch, add `--send --queue-url https://<data-storage-account>.queue.core.windows.net/search-index --limit 5`. The sending identity needs **Storage Queue Data Message Sender** and network access to the queue. Hosted web search for mentions is billed separately; see [Azure web search terms and availability](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/web-search).

## Checks

```powershell
dotnet test .\tests\TelegramAntiSpamBot.IntegrationTests --filter 'Category!=External'
```

For browser checks, see the [Playwright guide](tests/TelegramAntiSpamBot.WebTests/README.md).
