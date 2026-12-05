import { Suspense, lazy, useMemo } from 'react'
import { Button, Form, Input, InputNumber, Select, Space } from 'antd'
import { VendorKind } from '../lib/api/enums'
import { hasMapPlace, startView, vendorPoints } from '../mapPin'
import PlaceLookup from '../PlaceLookup'
import { ADDRESS_MAX, PLACE_MAX, validateCoordinates } from './referenceRows'
import type { ReferenceRow, ReferenceValues } from './referenceRows'

const PlaceMap = lazy(() => import('../PlaceMap'))

const KIND_OPTIONS = [
  { value: VendorKind.Unclassified, label: 'Not set' },
  { value: VendorKind.Physical, label: 'Physical (a shop or venue)' },
  { value: VendorKind.Remote, label: 'Remote (online, bank, transit)' },
  { value: VendorKind.Individual, label: 'Individual seller' },
]

/** Vendor-only fields. Coordinates are optional but come as a pair; a place can be as vague as a city. */
const LocationFields = ({ rows }: { rows: ReferenceRow[] }) => {
  const form = Form.useFormInstance<ReferenceValues>()
  const kind = Form.useWatch('kind', form)
  const latitude = Form.useWatch('latitude', form)
  const longitude = Form.useWatch('longitude', form)
  const address = Form.useWatch('address', form)
  const city = Form.useWatch('city', form)
  const region = Form.useWatch('region', form)
  const country = Form.useWatch('country', form)
  const start = useMemo(() => startView(vendorPoints(rows)), [rows])
  const point =
    typeof latitude === 'number' && typeof longitude === 'number' && !validateCoordinates(latitude, longitude)
      ? { latitude, longitude }
      : null
  return (
    <>
      <Form.Item name="kind" label="Kind">
        <Select options={KIND_OPTIONS} />
      </Form.Item>
      <Form.Item name="address" label="Address (optional)" rules={[{ max: ADDRESS_MAX }]}>
        <Input />
      </Form.Item>
      <Space.Compact block style={{ marginBottom: 24 }}>
        <Form.Item name="city" label="City" rules={[{ max: PLACE_MAX }]} style={{ flex: 2, marginBottom: 0 }}>
          <Input />
        </Form.Item>
        <Form.Item name="region" label="State" rules={[{ max: PLACE_MAX }]} style={{ flex: 1, marginBottom: 0 }}>
          <Input />
        </Form.Item>
        <Form.Item name="country" label="Country" rules={[{ max: PLACE_MAX }]} style={{ flex: 1, marginBottom: 0 }}>
          <Input />
        </Form.Item>
      </Space.Compact>
      <Form.Item noStyle dependencies={['latitude', 'longitude']}>
        {({ getFieldValue }) => {
          const message = validateCoordinates(
            getFieldValue('latitude') as number | null | undefined,
            getFieldValue('longitude') as number | null | undefined
          )
          return (
            <Form.Item
              label="Coordinates (optional)"
              validateStatus={message ? 'error' : undefined}
              help={message ?? undefined}
              style={{ marginBottom: 24 }}
            >
              <Space.Compact block>
                <Form.Item name="latitude" noStyle>
                  <InputNumber placeholder="Latitude" step={0.0001} style={{ width: '50%' }} />
                </Form.Item>
                <Form.Item name="longitude" noStyle>
                  <InputNumber placeholder="Longitude" step={0.0001} style={{ width: '50%' }} />
                </Form.Item>
              </Space.Compact>
            </Form.Item>
          )
        }}
      </Form.Item>
      {hasMapPlace(kind) && (
        <Form.Item
          label="Map"
          extra="Click the map or drag the pin to set the coordinates. Map tiles are loaded from OpenStreetMap."
          style={{ marginBottom: 24 }}
        >
          <Suspense fallback={<div style={{ height: 240 }} />}>
            <PlaceMap value={point} start={start} onChange={(p) => form.setFieldsValue(p)} />
          </Suspense>
          {point && (
            <Button size="small" style={{ marginTop: 8 }} onClick={() => form.setFieldsValue({ latitude: null, longitude: null })}>
              Clear pin
            </Button>
          )}
          <PlaceLookup
            values={{ address, city, region, country }}
            point={point}
            onUsePoint={(p) => form.setFieldsValue(p)}
            onUseAddress={(fields) => form.setFieldsValue(fields)}
          />
        </Form.Item>
      )}
    </>
  )
}

export default LocationFields
