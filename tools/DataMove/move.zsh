#!/usr/bin/env zsh
# The steps of the one-off move onto the platform, run from the owner's machine in this order (README.md has the whole runbook):
#   prepare      make the key pair on the host and fetch its public certificate
#   package      read the source (DATAMOVE_SOURCE), check it in a throwaway Postgres, write the encrypted load script
#   upload       temporary resource group and storage account; upload
#   load         the host loads it in one transaction and says match or mismatch
#   fingerprint  hash of every row on the host (compare before and after a restore)
#   cleanup      host files, run-command copies, temporary resource group, local files
# Everything but package needs UNION_RG and UNION_VM. Nothing here prints data, tokens or connection strings.
set -euo pipefail
tool_dir=${0:A:h}
root=${tool_dir:h:h}
# In memory: nothing of the move survives a reboot on this machine.
work=${DATAMOVE_WORK:-${XDG_RUNTIME_DIR:-/dev/shm}/budget-datamove-$UID}
group=belfast-datamove
container=payload
umask 077

die() { print -u2 -- "$*"; exit 1 }
need() { [[ -n ${(P)1:-} ]] || die "$1 is not set." }

# Runs a host script with run-command. Extra arguments are NAME=value lines set at its top. az reports success whatever the
# script did, so each script ends with a line that is checked here.
on_host() {
  local step=$1; shift
  need UNION_RG; need UNION_VM
  local script=$work/run-$step.sh output
  {
    sed -n '1,2p' $tool_dir/host/$step.sh
    for assignment in "$@"; do print -r -- "export ${assignment%%=*}=${(qq)assignment#*=}"; done
    sed -n '3,$p' $tool_dir/host/$step.sh
  } > $script
  output="$(az vm run-command invoke -g $UNION_RG -n $UNION_VM --command-id RunShellScript --scripts @$script --query 'value[0].message' -o tsv)"
  print -r -- "$output" > $work/$step.out
  print -r -- "$output" | sed '/-----BEGIN CERTIFICATE-----/,/-----END CERTIFICATE-----/d'
  [[ $output == *"datamove: $step ok"* ]] || die "The host step '$step' did not succeed."
}

# A new role assignment takes minutes to take effect.
retry() {
  for attempt in {1..30}; do
    "$@" >/dev/null 2>$work/az.err && return 0
    sleep 15
  done
  cat $work/az.err >&2
  return 1
}

staging=budget-datamove-pg
finish_package() { podman rm -f $staging >/dev/null 2>&1 || true; rm -f $work/export.json; rm -rf $work/tool }

package() {
  need DATAMOVE_SOURCE
  [[ -s $work/cert.pem ]] || die "No certificate: run prepare first."
  local port=14335 password
  password="$(head -c 24 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')"
  # Not the development database: the real rows go into a server whose files are in memory and gone afterwards.
  podman rm -f $staging >/dev/null 2>&1 || true
  rm -f $work/export.json $work/payload.cms $work/sha256 $work/verify.txt
  POSTGRES_PASSWORD=$password podman run -d --name $staging -e POSTGRES_PASSWORD --tmpfs /var/lib/postgresql/data \
    -p 127.0.0.1:$port:5432 docker.io/library/postgres:17 >/dev/null
  # -h: the image's initialization server listens on the socket only, so this waits for the real one.
  for i in {1..60}; do podman exec $staging pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1 && break; sleep 2; done
  export ConnectionStrings__BudgetDbConnection="Host=127.0.0.1;Port=$port;Database=staging;Username=postgres;Password=$password"

  dotnet build $root/tools/DataMove/DataMove.csproj --nologo -v q -o $work/tool >$work/build.log 2>&1 || die "Build failed: see $work/build.log"
  local datamove=(dotnet $work/tool/DataMove.dll)
  $datamove export $work/export.json
  $datamove import $work/export.json >/dev/null
  if ! $datamove verify $work/export.json >$work/verify.txt; then
    die "local verify: MISMATCH. The details hold real figures: read $work/verify.txt yourself."
  fi
  print "local verify: match"

  # One stream into encryption: the plaintext script is never a file.
  {
    $datamove sql-before $work/export.json
    podman exec $staging pg_dump -U postgres -d staging --data-only --no-owner --exclude-table='public."__EFMigrationsHistory"'
    $datamove sql-after $work/export.json
  } | openssl cms -encrypt -binary -aes-256-gcm -outform DER -recip $work/cert.pem -keyopt rsa_padding_mode:oaep -out $work/payload.cms
  sha256sum $work/payload.cms | cut -d' ' -f1 > $work/sha256
  print "packaged: $work/payload.cms (encrypted to the host's key)"
}

upload() {
  need UNION_RG; need UNION_VM
  [[ -s $work/payload.cms ]] || die "Nothing packaged: run package first."
  local location host me account id
  location="$(az vm show -g $UNION_RG -n $UNION_VM --query location -o tsv)"
  host="$(az vm show -g $UNION_RG -n $UNION_VM --query identity.principalId -o tsv)"
  me="$(az ad signed-in-user show --query id -o tsv)"
  [[ -n $host ]] || die "The VM has no identity."
  [[ "$(az group exists -n $group)" == false ]] || die "Resource group $group already exists: run cleanup first."

  az group create -n $group -l $location --tags purpose=datamove -o none
  account=belfastmove$(od -An -N5 -tx1 /dev/urandom | tr -d ' \n')
  print -r -- $account > $work/account
  az storage account create -g $group -n $account -l $location --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 \
    --allow-blob-public-access false --allow-shared-key-access false -o none
  # Soft delete and versioning off, so deleting really deletes.
  az storage account blob-service-properties update -g $group -n $account \
    --enable-delete-retention false --enable-container-delete-retention false --enable-versioning false -o none
  id="$(az storage account show -g $group -n $account --query id -o tsv)"
  az role assignment create --assignee-object-id $me --assignee-principal-type User --role 'Storage Blob Data Contributor' --scope $id -o none
  az role assignment create --assignee-object-id $host --assignee-principal-type ServicePrincipal --role 'Storage Blob Data Reader' --scope $id -o none
  retry az storage container create --auth-mode login --account-name $account -n $container
  retry az storage blob upload --auth-mode login --account-name $account -c $container -n payload.cms -f $work/payload.cms --overwrite true
  print "uploaded to a temporary storage account in $group"
}

cleanup() {
  need UNION_RG; need UNION_VM
  on_host cleanup
  if [[ "$(az group exists -n $group)" == true ]]; then
    [[ "$(az group show -n $group --query tags.purpose -o tsv)" == datamove ]] || die "$group is not the one this script made; not deleting it."
    # Role assignments first: deleting the account would leave them pointing at nothing.
    local id assignment
    for id in ${(f)"$(az storage account list -g $group --query '[].id' -o tsv)"}; do
      for assignment in ${(f)"$(az role assignment list --scope $id --query "[?scope=='$id'].id" -o tsv)"}; do
        az role assignment delete --ids $assignment -o none
      done
    done
    az group delete -n $group --yes -o none
  fi
  [[ "$(az group exists -n $group)" == false ]] || die "Resource group $group still exists."
  rm -rf $work
  print "temporary resources and local files removed"
}

mkdir -p $work && chmod 700 $work
case ${1:-} in
  prepare)
    on_host prepare
    sed -n '/-----BEGIN CERTIFICATE-----/,/-----END CERTIFICATE-----/p' $work/prepare.out > $work/cert.pem
    openssl x509 -in $work/cert.pem -noout || die "No certificate in the host's answer."
    [[ "$(<$work/prepare.out)" == *"target empty: yes"* ]] || die "The target database is not empty."
    ;;
  package)
    # The plaintext export and the staging server go whatever happens. A subshell, not an EXIT trap: zsh runs no trap when
    # errexit leaves the script from inside a function.
    trap 'finish_package; exit 130' INT TERM HUP
    set +e
    ( set -e; package )
    rc=$?
    set -e
    finish_package
    exit $rc
    ;;
  upload) upload ;;
  load)
    [[ -s $work/account && -s $work/sha256 ]] || die "Nothing uploaded: run upload first."
    on_host load "DATAMOVE_SHA256=$(<$work/sha256)" "DATAMOVE_BLOB_URL=https://$(<$work/account).blob.core.windows.net/$container/payload.cms"
    ;;
  fingerprint) on_host fingerprint ;;
  cleanup) cleanup ;;
  *) die "Usage: $0 prepare|package|upload|load|fingerprint|cleanup" ;;
esac
