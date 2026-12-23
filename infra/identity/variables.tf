variable "subscription_id" {
  type        = string
  description = "Azure subscription id."
}

variable "tenant_id" {
  type        = string
  description = "Entra tenant id."
}

variable "state_resource_group" {
  type        = string
  description = "Resource group (created by hand) holding the Terraform state account."
}

variable "tfstate_storage_account" {
  type        = string
  description = "Name of the storage account holding this layer's Terraform state (in state_resource_group). Kept out of the repo: the repo is public."
}

variable "github_repo" {
  type        = string
  description = "The repository whose workflows may use the deploy identity, in the immutable-id form of the OIDC subject: <owner>@<owner id>/<repo>@<repo id>. The ids go only in the gitignored terraform.tfvars."

  validation {
    condition     = can(regex("^[^/@]+@[0-9]+/[^/@]+@[0-9]+$", var.github_repo))
    error_message = "Expected <owner>@<owner id>/<repo>@<repo id>, for example acme@123/widgets@456."
  }
}

variable "app_owner_object_id" {
  type        = string
  description = "Object id of the one user allowed to sign in to the app. Kept out of the repo."
}

variable "admin_object_id" {
  type        = string
  description = "Object id of the account that runs Terraform: reads and writes the state. Not the sign-in user's day-to-day account."
}

# --- Budget on union (union.tf). Values come from the gitignored terraform.tfvars; see terraform.tfvars.example. ---

variable "union_label" {
  type        = string
  description = "The app's host name label on union (also the unix user and the database name). Must match the image's union.label (the Containerfile's UNION_LABEL)."

  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{1,23}$", var.union_label))
    error_message = "union_label must match ^[a-z][a-z0-9-]{1,23}$."
  }
}

variable "union_public_host" {
  type        = string
  description = "The app's public host name, <label>.<union's domain>: the sign-in redirect's host. Kept out of the repo: the repo is public."

  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{1,23}\\.[a-z0-9.-]+$", var.union_public_host)) && startswith(var.union_public_host, "${var.union_label}.")
    error_message = "union_public_host must be <union_label>.<domain>, the host name only (no scheme, no path)."
  }
}

variable "union_api_client_id" {
  type        = string
  description = "Client id of union's API registration (union's identity layer publishes it). The deploy identity is granted its `deploy` role."
}

variable "union_images_container_id" {
  type        = string
  description = "Resource id of union's images container (union's platform output images_container_id)."
}

variable "union_image_writer_role_name" {
  type        = string
  description = "Name of union's custom write-only role (union's platform output image_writer_role_name)."
}
