import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from '../lib/api/generated'
import type { BudgetCell } from '../lib/api/generated'

/** Budget rows whose month falls in the range (inclusive dates, `yyyy-MM-dd`). */
export const useBudgets = (from: string, to: string) =>
  useQuery({
    queryKey: ['budgets', from, to],
    staleTime: 300_000,
    queryFn: () => api.getBudgets(from, to),
  })

/** Saves changed cells in one request, then reloads every cached range so the grid and Insights show what is stored. */
export const useSaveBudgets = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: ['saveBudgets'],
    mutationFn: (cells: BudgetCell[]) => api.saveBudgets(cells),
    onSuccess: async () => {
      void queryClient.invalidateQueries({ queryKey: ['budgetComparison'] })
      await queryClient.invalidateQueries({ queryKey: ['budgets'] })
    },
  })
}
