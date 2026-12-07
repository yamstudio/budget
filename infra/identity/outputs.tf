# Not secrets: ids that become GitHub environment secrets (docs/releasing.md), so that they stay out of public logs.
output "tenant_id" {
  value = var.tenant_id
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
