/** Rounds to whole cents, so sums of cent amounts never show floating-point noise (0.1 + 0.2 is 0.30000000000000004). */
// `+ 0` turns -0 (a tiny negative rounded away) into 0, so a balance never shows as "-$0.00".
export const roundCents = (value: number) => Math.round(value * 100) / 100 + 0

/** The sum of cent amounts, rounded to cents once at the end. */
export const sumMoney = (values: Iterable<number>) => {
  let total = 0
  for (const value of values) total += value
  return roundCents(total)
}
