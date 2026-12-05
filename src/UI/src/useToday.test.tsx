import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { msUntilNextDay, useToday } from './useToday'

describe('msUntilNextDay', () => {
  it('counts to the next local midnight', () => {
    expect(msUntilNextDay(new Date(2026, 10, 27, 23, 59, 0))).toBe(60_000)
    expect(msUntilNextDay(new Date(2026, 10, 27, 0, 0, 0))).toBe(24 * 3_600_000)
  })

  it('handles month and year ends', () => {
    expect(msUntilNextDay(new Date(2026, 11, 31, 12, 0, 0))).toBe(12 * 3_600_000)
  })
})

describe('useToday', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date(2026, 11, 31, 23, 59, 0))
  })
  afterEach(() => vi.useRealTimers())

  it('moves to the new day at midnight and keeps the same object within a day', () => {
    const { result } = renderHook(() => useToday())
    const first = result.current
    expect(first.getFullYear()).toBe(2026)

    act(() => {
      vi.advanceTimersByTime(30_000)
    })
    expect(result.current).toBe(first)

    act(() => {
      vi.advanceTimersByTime(60_000)
    })
    expect(result.current.getFullYear()).toBe(2027)
    expect(result.current.getDate()).toBe(1)
  })

  it('catches up when the page becomes visible after the clock moved on without timers firing', () => {
    const { result } = renderHook(() => useToday())
    act(() => {
      vi.setSystemTime(new Date(2027, 0, 3, 9, 0, 0))
      document.dispatchEvent(new Event('visibilitychange'))
    })
    expect(result.current.getDate()).toBe(3)
  })

  it('stops its timer and listener on unmount', () => {
    const { unmount } = renderHook(() => useToday())
    unmount()
    expect(vi.getTimerCount()).toBe(0)
  })
})
