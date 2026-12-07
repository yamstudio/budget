# One-time: adopt the state storage that already exists. Delete this file once an apply has done it.
locals {
  state_account_id = "/subscriptions/${var.subscription_id}/resourceGroups/${var.state_resource_group}/providers/Microsoft.Storage/storageAccounts/${var.tfstate_storage_account}"
}

import {
  to = azurerm_storage_account.tfstate
  id = local.state_account_id
}

import {
  to = azurerm_storage_container.tfstate_identity
  id = "${local.state_account_id}/blobServices/default/containers/tfstate-identity"
}
