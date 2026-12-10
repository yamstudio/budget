import { describe, expect, it } from 'vitest'
import { theme, withMotion } from './theme'

describe('withMotion', () => {
  it('turns animations off and keeps the rest of the theme', () => {
    const still = withMotion(theme, false)
    expect(still.token).toEqual({ ...theme.token, motion: false })
    expect(still.components).toBe(theme.components)
  })

  it('leaves animations on when motion is allowed', () => {
    expect(withMotion(theme, true).token?.motion).toBe(true)
  })
})
