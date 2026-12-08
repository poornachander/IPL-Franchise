param(
    [string]$ResourceGroup = "ipl-store-rg",
    [string]$Account = "ipl-store-cosmos",
    [string]$Database = "ipl-store"
)

$ErrorActionPreference = "Stop"
az cosmosdb sql database create --resource-group $ResourceGroup --account-name $Account --name $Database

az cosmosdb sql container create --resource-group $ResourceGroup --account-name $Account --database-name $Database `
  --name products --partition-key-path "/id" --throughput 400
az cosmosdb sql container create --resource-group $ResourceGroup --account-name $Account --database-name $Database `
  --name carts --partition-key-path "/userId" --throughput 400
az cosmosdb sql container create --resource-group $ResourceGroup --account-name $Account --database-name $Database `
  --name orders --partition-key-path "/userId" --throughput 400
az cosmosdb sql container create --resource-group $ResourceGroup --account-name $Account --database-name $Database `
  --name idempotency --partition-key-path "/key" --throughput 400
az cosmosdb sql container create --resource-group $ResourceGroup --account-name $Account --database-name $Database `
  --name audit --partition-key-path "/productId" --throughput 400
