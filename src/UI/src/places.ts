import { VendorKind } from './gensrc/Api'
import type { Vendor } from './gensrc/Api'

export type VendorPlace = Pick<Vendor, 'kind' | 'address' | 'city' | 'region' | 'latitude' | 'longitude'>

const clean = (value: string | null | undefined) => value?.trim() ?? ''

/**
 * Where a vendor is, for display: "Springfield, IL · 1 Example St" for a physical vendor, "Online" for a remote one,
 * and nothing for individuals (no place is shown for a private person) and unclassified vendors.
 */
export const placeLine = (vendor: VendorPlace | undefined, withAddress = true): string => {
  if (!vendor) return ''
  if (vendor.kind === VendorKind.Remote) return 'Online'
  if (vendor.kind !== VendorKind.Physical) return ''
  const city = [clean(vendor.city), clean(vendor.region)].filter(Boolean).join(', ')
  return [city, withAddress ? clean(vendor.address) : ''].filter(Boolean).join(' · ')
}

/** The vendor's point, or null when it has none (or is an individual, whose coordinates are never shown). */
export const placePoint = (vendor: VendorPlace | undefined): { latitude: number; longitude: number } | null => {
  if (!vendor || vendor.kind === VendorKind.Individual) return null
  const { latitude, longitude } = vendor
  return typeof latitude === 'number' && typeof longitude === 'number' ? { latitude, longitude } : null
}

/** An external map page for a point. No API key and no request until the user follows the link. */
export const mapLink = (latitude: number, longitude: number): string =>
  `https://www.openstreetmap.org/?mlat=${latitude}&mlon=${longitude}#map=17/${latitude}/${longitude}`

/** vendor id -> short place line (no street, to fit a list row), for the vendors that have one. */
export const vendorPlaceMap = (vendors: Vendor[] | undefined): Map<number, string> =>
  new Map(
    (vendors ?? []).flatMap((v) => (v.vendorID !== undefined && placeLine(v, false) ? [[v.vendorID, placeLine(v, false)] as const] : []))
  )
