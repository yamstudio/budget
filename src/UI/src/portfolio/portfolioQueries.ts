import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from '../lib/api/generated'
import type {
  AccountInput,
  AssetCategoryInput,
  InstrumentAliasInput,
  InstrumentInput,
  InstrumentWeightsInput,
  TargetSetInput,
} from '../lib/api/generated'

const ACCOUNTS = ['accounts']
const HOLDINGS = ['holdings']
const IMPORTS = ['imports']
const CATEGORIES = ['asset-categories']
const INSTRUMENTS = ['instruments']
const TARGETS = ['targets']
const PENDING = ['pending-securities']
const ALIASES = ['instrument-aliases']

export const useAccounts = () => useQuery({ queryKey: ACCOUNTS, queryFn: () => api.getAccounts() })
export const useHoldings = () => useQuery({ queryKey: HOLDINGS, queryFn: () => api.getHoldings() })
export const useImports = () => useQuery({ queryKey: IMPORTS, queryFn: () => api.getImports() })

/** Everything on the page follows from accounts and imports, so a write refreshes all three. */
export const useRefreshPortfolio = () => {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([ACCOUNTS, HOLDINGS, IMPORTS, INSTRUMENTS, PENDING].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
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

export const useAssetCategories = () => useQuery({ queryKey: CATEGORIES, queryFn: () => api.getAssetCategories() })
export const useInstruments = (asOf: string) => useQuery({ queryKey: [...INSTRUMENTS, asOf], queryFn: () => api.getInstruments({ asOf }) })
export const useTargets = () => useQuery({ queryKey: TARGETS, queryFn: () => api.getTargets() })

/** The tree shapes what instruments need and how targets read, so a write refreshes all three. */
const useRefreshPlan = () => {
  const queryClient = useQueryClient()
  return () => Promise.all([CATEGORIES, INSTRUMENTS, TARGETS].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
}

export const useSaveCategories = () => {
  const refresh = useRefreshPlan()
  // Several at once when siblings are reordered; what did save is shown even if a later one fails.
  return useMutation({
    mutationFn: async (changes: { id?: number; input: AssetCategoryInput }[]) => {
      for (const { id, input } of changes) await (id === undefined ? api.createAssetCategory(input) : api.updateAssetCategory(id, input))
    },
    onSettled: refresh,
  })
}

export const useDeleteCategory = () => {
  const refresh = useRefreshPlan()
  return useMutation({ mutationFn: (id: number) => api.deleteAssetCategory(id), onSuccess: refresh })
}

export const useSaveInstrument = () => {
  const refresh = useRefreshPlan()
  return useMutation({
    // Settings first: they decide whether the instrument may have weights.
    mutationFn: async ({ id, settings, weights }: { id: number; settings?: InstrumentInput; weights?: InstrumentWeightsInput }) => {
      if (settings) await api.updateInstrument(id, settings)
      if (weights) await api.saveInstrumentWeights(id, weights)
    },
    onSettled: refresh,
  })
}

export const usePendingValues = () => useQuery({ queryKey: PENDING, queryFn: () => api.getPendingValues() })
export const useAliases = () => useQuery({ queryKey: ALIASES, queryFn: () => api.getInstrumentAliases() })

/** What a printed value means shapes holdings, what is held and what waits. */
const useRefreshSecurities = () => {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([INSTRUMENTS, PENDING, ALIASES, HOLDINGS, TARGETS].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
}

/** Creates or updates a security; with `alias`, the printed value then points to it. */
export const useSaveSecurity = () => {
  const refresh = useRefreshSecurities()
  return useMutation({
    mutationFn: async ({ id, input, alias }: { id?: number; input: InstrumentInput; alias?: InstrumentAliasInput }) => {
      const saved = await (id === undefined ? api.createInstrument(input) : api.updateInstrument(id, input))
      if (alias) await api.saveInstrumentAlias({ ...alias, instrumentID: saved.instrumentID })
    },
    onSettled: refresh,
  })
}

export const useDeleteSecurity = () => {
  const refresh = useRefreshSecurities()
  return useMutation({ mutationFn: (id: number) => api.deleteInstrument(id), onSuccess: refresh })
}

export const useSaveAlias = () => {
  const refresh = useRefreshSecurities()
  return useMutation({ mutationFn: (input: InstrumentAliasInput) => api.saveInstrumentAlias(input), onSuccess: refresh })
}

export const useSeedSecurities = () => {
  const refresh = useRefreshSecurities()
  return useMutation({ mutationFn: (list: api.SeedSecurity[]) => api.seedInstruments(list), onSuccess: refresh })
}

export const useSaveTargets = () => {
  const refresh = useRefreshPlan()
  return useMutation({ mutationFn: (input: TargetSetInput) => api.saveTargets(input), onSuccess: refresh })
}

export const useRemoveTargets = () => {
  const refresh = useRefreshPlan()
  return useMutation({ mutationFn: (effectiveFrom: string) => api.removeTargets(effectiveFrom), onSuccess: refresh })
}
