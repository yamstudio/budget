import type {
  ExpenseGrouping as ExpenseGroupingValue,
  ExpenseNecessity as ExpenseNecessityValue,
  IncomeGrouping as IncomeGroupingValue,
  VendorKind as VendorKindValue,
} from './generated'

// The generated client types enums as string unions. These objects give the same names a value to use
// (`VendorKind.Physical`, `Object.values(ExpenseNecessity)`); `satisfies` fails the build if the API's members change.
export const ExpenseGrouping = {
  Category: 'Category',
  Vendor: 'Vendor',
  PaymentMethod: 'PaymentMethod',
  Necessity: 'Necessity',
} as const satisfies { [K in ExpenseGroupingValue]: K }
export type ExpenseGrouping = ExpenseGroupingValue

export const IncomeGrouping = { Category: 'Category', Source: 'Source' } as const satisfies { [K in IncomeGroupingValue]: K }
export type IncomeGrouping = IncomeGroupingValue

export const ExpenseNecessity = {
  Unclassified: 'Unclassified',
  Essential: 'Essential',
  Discretionary: 'Discretionary',
} as const satisfies { [K in ExpenseNecessityValue]: K }
export type ExpenseNecessity = ExpenseNecessityValue

export const VendorKind = {
  Unclassified: 'Unclassified',
  Physical: 'Physical',
  Remote: 'Remote',
  Individual: 'Individual',
} as const satisfies { [K in VendorKindValue]: K }
export type VendorKind = VendorKindValue
