import { useRef, useState, type ComponentRef } from 'react'
import { Select } from 'antd'

/** Sentinel option value for "Add <typed text>"; ids are never negative. */
const ADD_NEW = -1

interface LookupSelectProps {
  value?: number
  onChange?: (value: number | undefined) => void
  options: { value: number; label: string }[]
  placeholder: string
  /** When given, typing a name that does not exist offers to create it. Must resolve to the new id. */
  onCreate?: (label: string) => Promise<number | undefined>
  /** Called when `onCreate` fails, so the caller can tell the user (the field is left as it was). */
  onError?: (error: unknown) => void
}

/** A searchable dropdown of lookup rows (vendor, category, ...) that can create a missing row on the fly. */
const LookupSelect = ({ value, onChange, options, placeholder, onCreate, onError }: LookupSelectProps) => {
  const [search, setSearch] = useState('')
  const [creating, setCreating] = useState(false)
  const ref = useRef<ComponentRef<typeof Select<number>>>(null)
  const typed = search.trim()
  const canAdd = !!onCreate && typed !== '' && !options.some((o) => o.label.toLowerCase() === typed.toLowerCase())

  /** Creates the typed name, then selects it. A failure is reported through `onError` and leaves the field as it was. */
  const create = async () => {
    setCreating(true)
    try {
      onChange?.(await onCreate!(typed))
    } catch (error) {
      onError?.(error)
    } finally {
      setCreating(false)
      setSearch('')
    }
  }

  return (
    <Select<number>
      ref={ref}
      onOpenChange={(open) => {
        // On a phone the keyboard covers the lower screen: bring the field to the top so its dropdown fits above the keyboard.
        if (open && window.matchMedia('(pointer: coarse)').matches) {
          setTimeout(() => ref.current?.nativeElement.scrollIntoView({ block: 'start', behavior: 'smooth' }), 50)
        }
      }}
      value={value}
      loading={creating}
      disabled={creating}
      placeholder={placeholder}
      options={canAdd ? [...options, { value: ADD_NEW, label: `Add “${typed}”` }] : options}
      showSearch={{
        onSearch: setSearch,
        filterOption: (input, option) => option?.value === ADD_NEW || (option?.label as string).toLowerCase().includes(input.toLowerCase()),
      }}
      onBlur={() => setSearch('')}
      onChange={(next) => (next === ADD_NEW ? void create() : onChange?.(next))}
    />
  )
}

export default LookupSelect
