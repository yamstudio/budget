import { useState } from 'react'
import { Alert, Button, Space, Typography } from 'antd'
import { inRegion, isAmbiguous, searchProblem } from './geocode'
import type { Candidate } from './geocode'
import { findAddress, findPlaces } from './geocodeClient'
import type { Point } from './mapPin'

interface PlaceFields {
  address?: string | null
  city?: string | null
  region?: string | null
  country?: string | null
}

type Result =
  | { kind: 'search'; candidates: Candidate[]; ambiguous: boolean }
  | { kind: 'reverse'; candidate: Candidate }
  | { kind: 'message'; text: string; error?: boolean }

const describe = (c: Candidate) => [c.address, [c.city, c.region].filter(Boolean).join(', ')].filter(Boolean).join(', ') || c.label

/**
 * Two button-triggered lookups for the vendor form, never automatic: "Find on map" (street, city and region to a pin) and
 * "Find address for pin". Each shows what it found and changes nothing until the user picks one.
 */
interface PlaceLookupProps {
  /** The address fields as typed, used for the search. */
  values: PlaceFields
  /** The current pin, used for the reverse lookup. */
  point: Point | null
  onUsePoint: (point: Point) => void
  onUseAddress: (fields: Pick<Candidate, 'address' | 'city' | 'region' | 'country'>) => void
}

const PlaceLookup = ({ values, point, onUsePoint, onUseAddress }: PlaceLookupProps) => {
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<Result | null>(null)
  const problem = searchProblem(values)

  const run = async (action: () => Promise<Result>) => {
    setBusy(true)
    setResult(null)
    try {
      setResult(await action())
    } catch {
      setResult({ kind: 'message', text: 'The lookup failed. Try again in a moment.', error: true })
    } finally {
      setBusy(false)
    }
  }

  const search = () =>
    run(async () => {
      const candidates = inRegion(await findPlaces(values), values.region)
      if (candidates.length === 0) {
        return { kind: 'message', text: 'No match. Check the city and street, or click the map to place the pin.' }
      }
      return { kind: 'search', candidates, ambiguous: isAmbiguous(candidates) }
    })

  const reverse = () =>
    run(async () => {
      const candidate = point && (await findAddress(point))
      return candidate ? { kind: 'reverse', candidate } : { kind: 'message', text: 'No address found for this pin.' }
    })

  return (
    <div style={{ marginTop: 8 }}>
      <Space wrap>
        <Button size="small" onClick={() => void search()} disabled={busy || !!problem} title={problem ?? undefined}>
          Find on map
        </Button>
        <Button size="small" onClick={() => void reverse()} disabled={busy || !point}>
          Find address for pin
        </Button>
      </Space>
      <Typography.Paragraph type="secondary" style={{ fontSize: 12, margin: '4px 0 0' }}>
        Lookups send the street, city and state (or the pin&apos;s position) to OpenStreetMap&apos;s Nominatim, only when you press a
        button.
      </Typography.Paragraph>
      {result?.kind === 'message' && (
        <Alert type={result.error ? 'error' : 'info'} showIcon message={result.text} style={{ marginTop: 8 }} />
      )}
      {result?.kind === 'search' && (
        <div style={{ marginTop: 8 }}>
          {result.ambiguous && (
            <Alert
              type="warning"
              showIcon
              message="These matches are far apart. Check the street and city before using one, or click the map instead."
              style={{ marginBottom: 8 }}
            />
          )}
          <Space orientation="vertical" size={4} style={{ width: '100%' }}>
            {result.candidates.map((c) => (
              <Button
                key={`${c.point.latitude},${c.point.longitude}`}
                block
                style={{ height: 'auto', whiteSpace: 'normal', textAlign: 'left' }}
                onClick={() => {
                  onUsePoint(c.point)
                  setResult(null)
                }}
              >
                Use this point: {describe(c)}
              </Button>
            ))}
          </Space>
        </div>
      )}
      {result?.kind === 'reverse' && (
        <Alert
          type="info"
          style={{ marginTop: 8 }}
          message={`Found: ${describe(result.candidate)}`}
          description="Using it replaces the address, city, state and country fields. The pin does not move."
          action={
            <Button
              size="small"
              onClick={() => {
                const { address, city, region, country } = result.candidate
                onUseAddress({ address, city, region, country })
                setResult(null)
              }}
            >
              Use
            </Button>
          }
        />
      )}
    </div>
  )
}

export default PlaceLookup
