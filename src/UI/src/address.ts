const DIRECTIONALS: Record<string, string> = {
  north: 'N',
  south: 'S',
  east: 'E',
  west: 'W',
  northeast: 'NE',
  northwest: 'NW',
  southeast: 'SE',
  southwest: 'SW',
}

const SUFFIXES: Record<string, string> = {
  street: 'St',
  avenue: 'Ave',
  boulevard: 'Blvd',
  place: 'Pl',
  road: 'Rd',
  highway: 'Hwy',
  drive: 'Dr',
  lane: 'Ln',
  court: 'Ct',
  parkway: 'Pkwy',
  square: 'Sq',
  terrace: 'Ter',
  circle: 'Cir',
}

const isNumber = (word: string) => /^\d/.test(word)

/**
 * A street line in USPS style (docs/vendor-places.md): no periods, standard suffixes, single-letter directionals.
 * Only used on lines that come from a lookup; a line the owner typed is never rewritten.
 * Spelled-out ordinals ("Fifth") are left alone, and so is a directional that is part of a street's name ("North Ave").
 */
export const normalizeAddress = (line: string): string => {
  const words = line.replace(/\./g, '').split(/\s+/).filter(Boolean)
  const out = [...words]
  const lower = (i: number) => words[i].toLowerCase()
  let end = words.length - 1
  if (end > 1 && DIRECTIONALS[lower(end)] && SUFFIXES[lower(end - 1)]) {
    out[end] = DIRECTIONALS[lower(end)] // "Main Street North" -> "Main St N"
    end -= 1
  }
  if (end > 0 && SUFFIXES[lower(end)]) out[end] = SUFFIXES[lower(end)]
  if (words.length > 2 && isNumber(words[0]) && DIRECTIONALS[lower(1)]) out[1] = DIRECTIONALS[lower(1)] // "43 East ..." -> "43 E ..."
  return out.join(' ')
}
