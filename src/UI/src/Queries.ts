import { QueryClient, mutationOptions, useMutation, useQuery } from '@tanstack/react-query'
import { addMonths, format, startOfMonth } from 'date-fns'
import * as api from './lib/api/generated'
import type { Expense, ExpenseCategory, ExpenseInput, Income, IncomeInput, Vendor } from './lib/api/generated'
import type { ExpenseGrouping, IncomeGrouping } from './lib/api/enums'
import { removeFromRanges, saveInRanges } from './entryCache'
import type { EntryKey } from './entryCache'
import { useToday } from './useToday'

/** How long a list of lookup rows (vendors, categories, ...) is trusted. Finite, so a change made on another device shows up on focus. */
export const LOOKUP_STALE_MS = 300_000

const day = (date: Date) => format(date, 'yyyy-MM-dd')

/** The entries of one kind in a date range, cached per range. */
const useEntryRange = <T>(key: EntryKey, fetch: (from: string, to: string) => Promise<T[]>, fromDate: Date, toDate: Date) =>
  useQuery({
    initialData: undefined,
    queryKey: [key, day(fromDate), day(toDate)],
    staleTime: 300_000,
    queryFn: () => fetch(day(fromDate), day(toDate)),
  })

export const useExpenses = (fromDate: Date, toDate: Date) =>
  useEntryRange('expenses', (from, to) => api.getExpenses(from, to), fromDate, toDate)
export const useIncomes = (fromDate: Date, toDate: Date) =>
  useEntryRange('incomes', (from, to) => api.getIncomes(from, to), fromDate, toDate)

interface EntryMutations<T, TInput> {
  key: EntryKey
  /** The mutation keys, e.g. 'Expense' gives 'createExpense'. */
  label: string
  /** Which Insights figures a change of this kind makes stale. */
  insights: 'expenseBreakdown' | 'incomeBreakdown'
  idOf: (row: T) => number | undefined
  create: (input: TInput) => Promise<T>
  update: (id: number, input: TInput) => Promise<T>
  remove: (id: number) => Promise<T>
}

/**
 * Create, update and delete for one kind of entry, each keeping every cached date range and the Insights figures in step with
 * what the server answered. Expenses and incomes differ only in the configuration, so they share this.
 */
const entryMutations = <T extends { date?: string }, TInput>(config: EntryMutations<T, TInput>) => ({
  create: (queryClient: QueryClient) =>
    mutationOptions({
      mutationKey: [`create${config.label}`],
      mutationFn: (input: TInput) => config.create(input),
      onSuccess: (row) => {
        saveInRanges(queryClient, config.key, row, config.idOf)
        invalidateBreakdowns(queryClient, config.insights)
      },
    }),
  update: (queryClient: QueryClient) =>
    mutationOptions({
      mutationKey: [`update${config.label}`],
      mutationFn: ({ id, input }: { id: number; input: TInput }) => config.update(id, input),
      onSuccess: (row) => {
        saveInRanges(queryClient, config.key, row, config.idOf)
        invalidateBreakdowns(queryClient, config.insights)
      },
    }),
  remove: (queryClient: QueryClient) =>
    mutationOptions({
      mutationKey: [`delete${config.label}`],
      mutationFn: (id: number) => config.remove(id),
      onSuccess: (row) => {
        removeFromRanges(queryClient, config.key, config.idOf(row), config.idOf)
        invalidateBreakdowns(queryClient, config.insights)
      },
    }),
})

const expenseMutations = entryMutations<Expense, ExpenseInput>({
  key: 'expenses',
  label: 'Expense',
  insights: 'expenseBreakdown',
  idOf: (expense) => expense.expenseID,
  create: (input) => api.createExpense(input),
  update: (id, input) => api.updateExpense(id, input),
  remove: (id) => api.deleteExpense(id),
})
export const useCreateExpense = (queryClient: QueryClient) => useMutation(expenseMutations.create(queryClient))
export const useUpdateExpense = (queryClient: QueryClient) => useMutation(expenseMutations.update(queryClient))
export const useDeleteExpense = (queryClient: QueryClient) => useMutation(expenseMutations.remove(queryClient))

const incomeMutations = entryMutations<Income, IncomeInput>({
  key: 'incomes',
  label: 'Income',
  insights: 'incomeBreakdown',
  idOf: (income) => income.incomeID,
  create: (input) => api.createIncome(input),
  update: (id, input) => api.updateIncome(id, input),
  remove: (id) => api.deleteIncome(id),
})
export const useCreateIncome = (queryClient: QueryClient) => useMutation(incomeMutations.create(queryClient))
export const useUpdateIncome = (queryClient: QueryClient) => useMutation(incomeMutations.update(queryClient))
export const useDeleteIncome = (queryClient: QueryClient) => useMutation(incomeMutations.remove(queryClient))

export const useExpenseCategories = () =>
  useQuery({
    initialData: undefined,
    queryKey: ['expenseCategories'],
    queryFn: () => api.getExpenseCategories(),
    staleTime: LOOKUP_STALE_MS,
  })

/** Marks the insight figures stale. Deliberately not awaited: the mutation is done once the server answered, the refetch happens behind it. */
const invalidateBreakdowns = (queryClient: QueryClient, kind: 'expenseBreakdown' | 'incomeBreakdown') => {
  if (kind === 'expenseBreakdown') void queryClient.invalidateQueries({ queryKey: ['budgetComparison'] })
  void queryClient.invalidateQueries({ queryKey: [kind] })
}

/** Frequent past expenses, offered as starting points. They name lookup rows, so anything that renames or deletes one must refresh them. */
export const EXPENSE_TEMPLATES_KEY = 'expenseTemplates'

export const useExpenseTemplates = () => {
  const today = useToday()
  const to = format(today, 'yyyy-MM-dd')
  return useQuery({
    initialData: undefined,
    queryKey: [EXPENSE_TEMPLATES_KEY, to],
    queryFn: () =>
      api.getExpenseTemplates(format(startOfMonth(addMonths(today, -6)), 'yyyy-MM-dd'), to, 3, 10, {
        aggregateByAmount: true,
        aggregateByExpenseCategory: true,
        aggregateByPaymentMethod: true,
        aggregateByVendor: true,
      }),
    staleTime: LOOKUP_STALE_MS,
  })
}

export const useIncomeCategories = () =>
  useQuery({
    initialData: undefined,
    queryKey: ['incomeCategories'],
    queryFn: () => api.getIncomeCategories(),
    staleTime: LOOKUP_STALE_MS,
  })

export const useIncomeSources = () =>
  useQuery({
    initialData: undefined,
    queryKey: ['incomeSources'],
    queryFn: () => api.getIncomeSources(),
    staleTime: LOOKUP_STALE_MS,
  })

export const usePaymentMethods = () =>
  useQuery({
    initialData: undefined,
    queryKey: ['paymentMethods'],
    queryFn: () => api.getPaymentMethods(),
    staleTime: LOOKUP_STALE_MS,
  })

export const useVendors = () =>
  useQuery({ initialData: undefined, queryKey: ['vendors'], queryFn: () => api.getVendors(), staleTime: LOOKUP_STALE_MS })
export const useCreateVendor = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['createVendor'],
    mutationFn: (createVendorRequest: Omit<Vendor, 'vendorID'>) => api.createVendor(createVendorRequest),
    onSuccess: (data) => {
      const vendors = queryClient.getQueryData<Vendor[]>(['vendors'])
      if (vendors) {
        queryClient.setQueryData(['vendors'], [...vendors, data])
      }
    },
  })

export const useUpdateExpenseCategory = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['updateExpenseCategory'],
    mutationFn: (category: ExpenseCategory) => api.updateExpenseCategory(category.expenseCategoryID!, category),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['expenseCategories'] })
      void queryClient.invalidateQueries({ queryKey: [EXPENSE_TEMPLATES_KEY] })
      invalidateBreakdowns(queryClient, 'expenseBreakdown')
    },
  })

export type ExpenseBreakdownQuery = { fromDate: string; toDate: string; groupBy: ExpenseGrouping } & NonNullable<
  Parameters<typeof api.getExpenseBreakdown>[3]
>
export type BudgetComparisonQuery = { fromDate: string; toDate: string } & NonNullable<Parameters<typeof api.getBudgetComparison>[2]>
export type IncomeBreakdownQuery = { fromDate: string; toDate: string; groupBy: IncomeGrouping } & NonNullable<
  Parameters<typeof api.getIncomeBreakdown>[3]
>

export const useExpenseBreakdown = (query: ExpenseBreakdownQuery, enabled = true) =>
  useQuery({
    enabled,
    queryKey: ['expenseBreakdown', query],
    staleTime: 300_000,
    queryFn: () => {
      const { fromDate, toDate, groupBy, ...filters } = query
      return api.getExpenseBreakdown(fromDate, toDate, groupBy, filters)
    },
  })

export const useIncomeBreakdown = (query: IncomeBreakdownQuery, enabled = true) =>
  useQuery({
    enabled,
    queryKey: ['incomeBreakdown', query],
    staleTime: 300_000,
    queryFn: () => {
      const { fromDate, toDate, groupBy, ...options } = query
      return api.getIncomeBreakdown(fromDate, toDate, groupBy, options)
    },
  })

export const useBudgetComparison = (query: BudgetComparisonQuery, enabled = true) =>
  useQuery({
    enabled,
    queryKey: ['budgetComparison', query],
    staleTime: 300_000,
    queryFn: () => {
      const { fromDate, toDate, ...filters } = query
      return api.getBudgetComparison(fromDate, toDate, filters)
    },
  })
