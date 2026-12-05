import { ExpenseNecessity } from '../lib/api/enums'
import type { ExpenseCategory, PaymentMethod, Vendor } from '../lib/api/generated'
import FilterPanel, { filterField, lookupOptions } from '../FilterPanel'
import { activeFilterCount } from './insightsParams'
import type { InsightsParams } from './insightsParams'

export const NECESSITY_OPTIONS = Object.values(ExpenseNecessity).map((value) => ({ value, label: value }))

const Filters = ({
  params,
  update,
  categories,
  vendors,
  paymentMethods,
  narrow,
}: {
  params: InsightsParams
  update: (patch: Partial<InsightsParams>) => void
  categories?: ExpenseCategory[]
  vendors?: Vendor[]
  paymentMethods?: PaymentMethod[]
  narrow: boolean
}) => (
  <FilterPanel
    narrow={narrow}
    count={activeFilterCount(params)}
    fields={[
      filterField({
        placeholder: 'Categories',
        options: lookupOptions(categories, (c) => c.expenseCategoryID),
        value: params.categoryIds,
        onChange: (categoryIds) => update({ categoryIds }),
      }),
      filterField({
        placeholder: 'Vendors',
        options: lookupOptions(vendors, (v) => v.vendorID),
        value: params.vendorIds,
        onChange: (vendorIds) => update({ vendorIds }),
      }),
      filterField({
        placeholder: 'Payment methods',
        options: lookupOptions(paymentMethods, (p) => p.paymentMethodID),
        value: params.paymentMethodIds,
        onChange: (paymentMethodIds) => update({ paymentMethodIds }),
      }),
      filterField({
        placeholder: 'Essential / discretionary',
        options: NECESSITY_OPTIONS,
        value: params.necessities,
        onChange: (necessities) => update({ necessities }),
      }),
    ]}
  />
)
export default Filters
