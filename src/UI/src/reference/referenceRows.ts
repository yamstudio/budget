import { VendorKind } from '../lib/api/enums'
import type { ExpenseNecessity } from '../lib/api/enums'

export const NAME_MAX = 64
export const DESCRIPTION_MAX = 256
export const ADDRESS_MAX = 256
export const PLACE_MAX = 64

/** Vendor-only fields. An update replaces the row, so every save of a vendor must send all of them. */
export interface LocationFields {
  kind?: VendorKind
  address?: string | null
  city?: string | null
  region?: string | null
  country?: string | null
  latitude?: number | null
  longitude?: number | null
}

/** What every lookup table has in common (vendor, payment method, categories, income source). */
export interface ReferenceRow extends LocationFields {
  displayName: string | null
  description: string | null
  /** Only expense categories have one. */
  necessity?: ExpenseNecessity
}

export interface ReferenceValues extends LocationFields {
  displayName: string
  /** Undefined when the field was never touched (a new row). */
  description?: string
  necessity?: ExpenseNecessity
}

export const sortedByName = <T extends ReferenceRow>(rows: T[] | undefined): T[] =>
  [...(rows ?? [])].sort((a, b) => (a.displayName ?? '').localeCompare(b.displayName ?? '', undefined, { sensitivity: 'base' }))

/** Case-insensitive match on name or description; an empty query keeps everything. */
export const searchRows = <T extends ReferenceRow>(rows: T[], q: string): T[] => {
  const needle = q.trim().toLowerCase()
  return needle === '' ? rows : rows.filter((row) => `${row.displayName ?? ''} ${row.description ?? ''}`.toLowerCase().includes(needle))
}

/**
 * An error message for a name, or null when it is acceptable: required, within the column limit, and not already used by another row
 * (compared case-insensitively, since "Visa" and "visa " are the same card to a person).
 */
export const validateName = (name: string, rows: ReferenceRow[], editingIndex?: number): string | null => {
  const trimmed = name.trim()
  if (trimmed === '') return 'Enter a name'
  if (trimmed.length > NAME_MAX) return `Keep it under ${NAME_MAX} characters`
  const duplicate = rows.some((row, i) => i !== editingIndex && (row.displayName ?? '').trim().toLowerCase() === trimmed.toLowerCase())
  return duplicate ? 'That name already exists' : null
}

/** The request body for saving: names are trimmed, and a blank description falls back to the name (the API requires one). */
export const toRow = (values: ReferenceValues): ReferenceRow => {
  const displayName = values.displayName.trim()
  const description = (values.description ?? '').trim()
  return {
    displayName,
    description: description === '' ? displayName : description,
    ...(values.necessity === undefined ? {} : { necessity: values.necessity }),
    ...(values.kind === undefined ? {} : toLocation(values)),
  }
}

const blankToNull = (text: string | null | undefined) => {
  const trimmed = (text ?? '').trim()
  return trimmed === '' ? null : trimmed
}

/** Vendor fields for saving: text is trimmed and blank becomes null; coordinates come as a pair or not at all. */
export const toLocation = (values: LocationFields): Required<LocationFields> => {
  const hasCoordinates = values.latitude != null && values.longitude != null
  return {
    kind: values.kind ?? VendorKind.Unclassified,
    address: blankToNull(values.address),
    city: blankToNull(values.city),
    region: blankToNull(values.region),
    country: blankToNull(values.country),
    latitude: hasCoordinates ? values.latitude! : null,
    longitude: hasCoordinates ? values.longitude! : null,
  }
}

/** An error message for the coordinate pair, or null when it is acceptable (both empty, or both a real point on the globe). */
export const validateCoordinates = (latitude: number | null | undefined, longitude: number | null | undefined): string | null => {
  if ((latitude == null) !== (longitude == null)) return 'Enter both latitude and longitude, or neither'
  if (latitude == null || longitude == null) return null
  if (latitude < -90 || latitude > 90) return 'Latitude must be between -90 and 90'
  if (longitude < -180 || longitude > 180) return 'Longitude must be between -180 and 180'
  return null
}

/** One line for the list: the kind (once classified) and where it is, e.g. "Physical · New York, NY". */
export const locationSummary = (row: LocationFields): string => {
  const place = [row.city, row.region].filter((part) => part && part.trim() !== '').join(', ')
  const kind = row.kind === undefined || row.kind === VendorKind.Unclassified ? '' : row.kind
  return [kind, place].filter(Boolean).join(' · ')
}

/** A description that merely repeats the name is noise in a list. */
export const visibleDescription = (row: ReferenceRow) => (row.description === row.displayName ? '' : (row.description ?? ''))
