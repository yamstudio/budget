import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from '../lib/api/generated'
import type { AccountInput } from '../lib/api/generated'

const ACCOUNTS = ['accounts']
const HOLDINGS = ['holdings']
const IMPORTS = ['imports']

export const useAccounts = () => useQuery({ queryKey: ACCOUNTS, queryFn: () => api.getAccounts() })
export const useHoldings = () => useQuery({ queryKey: HOLDINGS, queryFn: () => api.getHoldings() })
export const useImports = () => useQuery({ queryKey: IMPORTS, queryFn: () => api.getImports() })

/** Everything on the page follows from accounts and imports, so a write refreshes all three. */
export const useRefreshPortfolio = () => {
  const queryClient = useQueryClient()
  return () => Promise.all([ACCOUNTS, HOLDINGS, IMPORTS].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
}

export const useSaveAccount = () => {
  const refresh = useRefreshPortfolio()
  return useMutation({
    mutationFn: ({ id, input }: { id?: number; input: AccountInput }) =>
      id === undefined ? api.createAccount(input) : api.updateAccount(id, input),
    onSuccess: refresh,
  })
}

export const useDeleteAccount = () => {
  const refresh = useRefreshPortfolio()
  return useMutation({ mutationFn: (id: number) => api.deleteAccount(id), onSuccess: refresh })
}

export const useRevertImport = () => {
  const refresh = useRefreshPortfolio()
  return useMutation({ mutationFn: (id: number) => api.revertImport(id), onSuccess: refresh })
}

// Mutations, not plain calls, so that an ended session raises the sign-in banner.
export const usePreviewImport = () => useMutation({ mutationFn: (bundle: unknown) => api.previewImport(bundle) })
export const useCommitImport = () => useMutation({ mutationFn: (bundle: unknown) => api.commitImport(bundle) })
