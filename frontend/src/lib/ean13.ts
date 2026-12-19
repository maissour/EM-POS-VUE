/**
 * EAN-13 barcodes: the 13-digit codes printed on most retail products.
 * The last digit is a checksum of the first 12, so a mistyped code is caught before it is saved.
 */

/** Checksum digit for the first 12 digits. */
export function ean13CheckDigit(first12: string): number {
  const sum = [...first12].reduce(
    (total, digit, index) => total + Number(digit) * (index % 2 === 0 ? 1 : 3),
    0,
  )
  return (10 - (sum % 10)) % 10
}

export function isValidEan13(code: string): boolean {
  return /^\d{13}$/.test(code) && ean13CheckDigit(code.slice(0, 12)) === Number(code[12])
}

/**
 * A code for a product sold without a barcode (bread, loose items), to print on a shelf label.
 * Prefix 200 is reserved for in-store use, so it never matches a manufacturer's barcode.
 */
export function internalEan13(sequence: number): string {
  const first12 = `200${String(sequence).padStart(9, '0')}`
  return `${first12}${ean13CheckDigit(first12)}`
}
