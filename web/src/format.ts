/** Turns "2025-03-10" into "10.03.2025". No Date object, so no time zone can shift the day. */
export function formatDate(isoDate: string | null): string {
  return isoDate ? isoDate.split('-').reverse().join('.') : 'ohne Datum'
}

export const formatOptional = (value: string | number | null) => value ?? '–'
