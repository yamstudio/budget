import { describe, expect, it } from 'vitest'
import { roundCents, sumMoney } from './money'

describe('money', () => {
  it('rounds to cents', () => {
    expect(roundCents(0.1 + 0.2)).toBe(0.3)
    expect(roundCents(1.005 * 100) / 100).toBeCloseTo(1.0, 2)
    expect(Object.is(roundCents(-0.004), 0)).toBe(true)
  })

  it('sums without floating-point noise', () => {
    expect(sumMoney([0.1, 0.2])).toBe(0.3)
    expect(sumMoney([19.99, 5.01, 0.1, 0.2])).toBe(25.3)
    expect(sumMoney([])).toBe(0)
    expect(sumMoney(new Set([1.1, 2.2, 3.3]))).toBe(6.6)
  })
})
