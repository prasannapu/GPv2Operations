export interface ParsedKbReference {
  number: string
  version?: string
  raw: string
  start: number
  end: number
}

const referencePattern = /\b(KB\d{7})(?:\s+v?(\d+(?:\.\d+)*))?\b/gi

export function parseKbReferences(content: string): ParsedKbReference[] {
  const references: ParsedKbReference[] = []
  for (const match of content.matchAll(referencePattern)) {
    const raw = match[0]
    const number = match[1]
    if (!number || match.index === undefined) continue
    references.push({
      number: number.toUpperCase(),
      version: match[2],
      raw,
      start: match.index,
      end: match.index + raw.length,
    })
  }
  return references
}

export function kbReferenceKey(number: string, version?: string): string {
  return `${number.toUpperCase()}|${version ?? ''}`
}
