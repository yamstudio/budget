variable "subscription_id" {
  type        = string
  description = "Azure subscription id."
}

variable "tenant_id" {
  type        = string
  description = "Entra tenant id."
}

variable "web_resource_group" {
  type        = string
  description = "Resource group holding the web app, its plan and the Terraform state account."
}

variable "sql_server_name" {
  type        = string
  description = "Name of the SQL server dedicated to this app (in web_resource_group). Kept out of the repo: the repo is public."
}

variable "tfstate_storage_account" {
  type        = string
  description = "Storage account holding Terraform state (in web_resource_group)."
}

variable "tfstate_container" {
  type        = string
  description = "Blob container holding the APP layer's state (infra/budget.tfstate). Not this layer's state."
  default     = "tfstate"
}

variable "github_repo_immutable" {
  type        = string
  description = "The repository whose workflows may use the CI identities, in the immutable-id form of the OIDC subject: <owner>@<owner id>/<repo>@<repo id>. The ids go only in the gitignored terraform.tfvars."

  validation {
    condition     = can(regex("^[^/@]+@[0-9]+/[^/@]+@[0-9]+$", var.github_repo_immutable))
    error_message = "Expected <owner>@<owner id>/<repo>@<repo id>, for example acme@123/widgets@456."
  }
}

# --- Sign-in app registration (signin_app.tf) ---

variable "app_owner_object_id" {
  type        = string
  description = "Object id of the one user allowed to sign in to the app (and owner of the identities)."
}

variable "signin_scope_id" {
  type        = string
  description = "Id of the sign-in app registration's user_impersonation permission scope (tenant-specific, so not in the repo)."
}
