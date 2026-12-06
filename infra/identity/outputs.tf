# Not secrets: client ids are public identifiers. They become GitHub *environment variables*
# (AZURE_CLIENT_ID), see docs/identities.md "Manual steps".
output "client_ids" {
  description = "Client id of each CI identity, keyed by name (plan, infra, deploy, migrate)."
  value       = { for k, a in azuread_application.ci : k => a.client_id }
}

output "tenant_id" {
  value = var.tenant_id
}

output "subscription_id" {
  value = var.subscription_id
}

output "signin_client_id" {
  description = "Client id of the sign-in app registration: the aad_client_id value for infra/ (TF_VARS)."
  value       = azuread_application.web.client_id
}

output "union_deploy_client_id" {
  description = "Client id of the union deploy identity: the UNION_DEPLOY_CLIENT_ID environment secret of `production`."
  value       = azuread_application.union_deploy.client_id
}

output "union_deploy_object_id" {
  description = "Object id of that identity's service principal: the app's namespace on union (UNION_DEPLOY_OBJECT_ID). Never recreate the identity."
  value       = azuread_service_principal.union_deploy.object_id
}

output "union_signin_client_id" {
  description = "Client id of the sign-in registration on union: APP_ENTRA_CLIENT_ID in the UNION_APP_ENV environment secret."
  value       = azuread_application.union_signin.client_id
}
