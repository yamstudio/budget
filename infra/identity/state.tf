# The resource group is created and permissioned by hand and is only read here.
data "azurerm_resource_group" "state" {
  name = var.state_resource_group
}

# The Terraform state storage: a private, versioned, Entra-only account holding this layer's state.
#
# This layer manages the account that holds its own state, so a first apply from nothing uses local state and is then
# migrated (docs/identities.md, "From nothing"). Losing this account loses the state: nothing here may be destroyed.
resource "azurerm_storage_account" "tfstate" {
  name                = var.tfstate_storage_account
  resource_group_name = data.azurerm_resource_group.state.name
  location            = data.azurerm_resource_group.state.location

  account_kind             = "StorageV2"
  account_tier             = "Standard"
  account_replication_type = "LRS"
  min_tls_version          = "TLS1_2"

  # No keys and no anonymous access: only Entra identities with a role on the account can read or write state.
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  allow_nested_items_to_be_public = false

  blob_properties {
    versioning_enabled = true

    delete_retention_policy {
      days = 30
    }
    container_delete_retention_policy {
      days = 30
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

# This layer's state. No workflow identity may have any right on this container.
resource "azurerm_storage_container" "tfstate_identity" {
  name                  = "tfstate-identity"
  storage_account_id    = azurerm_storage_account.tfstate.id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}

# Subscription Owner does not grant access to blob data. The admin account needs this role to run Terraform against
# the state in this account.
resource "azurerm_role_assignment" "owner_state" {
  scope                = azurerm_storage_account.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = var.admin_object_id
}
