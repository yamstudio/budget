import { QueryClient, useMutation, useQuery } from '@tanstack/react-query'
import { addMonths, format, startOfMonth } from 'date-fns'
import * as api from './lib/api/generated'
import type { Expense, ExpenseCategory, ExpenseInput, Income, IncomeInput, Vendor } from './lib/api/generated'
import type { ExpenseGrouping, IncomeGrouping } from './lib/api/enums'
import { useToday } from './useToday'

/** How long a list of lookup rows (vendors, categories, ...) is trusted. Finite, so a change made on another device shows up on focus. */
export const LOOKUP_STALE_MS = 300_000

export const useExpenses = (fromDate: Date, toDate: Date) =>
  useQuery({
    initialData: undefined,
    queryKey: ['expenses', format(fromDate, 'yyyy-MM-dd'), format(toDate, 'yyyy-MM-dd')],
    staleTime: 300_000,
    queryFn: () => api.getExpenses(format(fromDate, 'yyyy-MM-dd'), format(toDate, 'yyyy-MM-dd')),
  })
const queryExpenses = (queryClient: QueryClient, date: string) =>
  queryClient
    .getQueriesData({
      exact: false,
      queryKey: ['expenses'],
      predicate: ({ queryKey, state }) =>
        queryKey.length === 3 &&
        (queryKey[1] as string).localeCompare(date) <= 0 &&
        (queryKey[2] as string).localeCompare(date) >= 0 &&
        Array.isArray(state.data),
    })
    .map(([queryKey, expenses]) => ({ queryKey: queryKey as string[], expenses: expenses as Expense[] }))
export const useCreateExpense = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['createExpense'],
    mutationFn: (input: ExpenseInput) => api.createExpense(input),
    onSuccess: (data) => {
      queryExpenses(queryClient, data.date!).forEach(({ queryKey, expenses }) => {
        queryClient.setQueryData(queryKey, [...expenses, data])
      })
      invalidateBreakdowns(queryClient, 'expenseBreakdown')
    },
  })
export const useUpdateExpense = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['updateExpense'],
    mutationFn: ({ expenseID, input }: { expenseID: number; input: ExpenseInput }) => api.updateExpense(expenseID, input),
    onSuccess: (data) => {
      const { date, expenseID } = data
      queryExpenses(queryClient, date!).forEach(({ queryKey, expenses }) => {
        queryClient.setQueryData(
          queryKey,
          expenses.map((expense) => (expense.expenseID === expenseID ? data : expense))
        )
      })
      invalidateBreakdowns(queryClient, 'expenseBreakdown')
    },
  })
export const useDeleteExpense = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['deleteExpense'],
    mutationFn: (expenseID: number) => api.deleteExpense(expenseID),
    onSuccess: (data) => {
      const { date, expenseID } = data
      queryExpenses(queryClient, date!).forEach(({ queryKey, expenses }) => {
        queryClient.setQueryData(
          queryKey,
          expenses.filter((expense) => expense.expenseID !== expenseID)
        )
      })
      invalidateBreakdowns(queryClient, 'expenseBreakdown')
    },
  })

export const useIncomes = (fromDate: Date, toDate: Date) =>
  useQuery({
    initialData: undefined,
    queryKey: ['incomes', format(fromDate, 'yyyy-MM-dd'), format(toDate, 'yyyy-MM-dd')],
    staleTime: 300_000,
    queryFn: () => api.getIncomes(format(fromDate, 'yyyy-MM-dd'), format(toDate, 'yyyy-MM-dd')),
  })
const queryIncomes = (queryClient: QueryClient, date: string) =>
  queryClient
    .getQueriesData({
      exact: false,
      queryKey: ['incomes'],
      predicate: ({ queryKey, state }) =>
        queryKey.length === 3 &&
        (queryKey[1] as string).localeCompare(date) <= 0 &&
        (queryKey[2] as string).localeCompare(date) >= 0 &&
        Array.isArray(state.data),
    })
    .map(([queryKey, incomes]) => ({ queryKey: queryKey as string[], incomes: incomes as Income[] }))
export const useCreateIncome = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['createIncome'],
    mutationFn: (input: IncomeInput) => api.createIncome(input),
    onSuccess: (data) => {
      queryIncomes(queryClient, data.date!).forEach(({ queryKey, incomes }) => {
        queryClient.setQueryData(queryKey, [...incomes, data])
      })
      invalidateBreakdowns(queryClient, 'incomeBreakdown')
    },
  })
export const useUpdateIncome = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['updateIncome'],
    mutationFn: ({ incomeID, input }: { incomeID: number; input: IncomeInput }) => api.updateIncome(incomeID, input),
    onSuccess: (data) => {
      const { date, incomeID } = data
      queryIncomes(queryClient, date!).forEach(({ queryKey, incomes }) => {
        queryClient.setQueryData(
          queryKey,
          incomes.map((income) => (income.incomeID === incomeID ? data : income))
        )
      })
      invalidateBreakdowns(queryClient, 'incomeBreakdown')
    },
  })
export const useDeleteIncome = (queryClient: QueryClient) =>
  useMutation({
    mutationKey: ['deleteIncome'],
    mutationFn: (incomeID: number) => api.deleteIncome(incomeID),
    onSuccess: (data) => {
      const { date, incomeID } = data
      queryIncomes(queryClient, date!).forEach(({ queryKey, incomes }) => {
        queryClient.setQueryData(
          queryKey,
          incomes.filter((income) => income.incomeID !== incomeID)
        )
      })
      invalidateBreakdowns(queryClient, 'incomeBreakdown')
    },
  })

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
