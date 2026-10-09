// API sözleşmesinden (src/api/openapi.json) TypeScript tipleri üretir: src/api/types.gen.ts
// Sözleşme backend testleriyle güncel tutulur (ApiContractTests). Çalıştırmak için: npm run api:types
// CI, üretilen dosyanın sözleşmeyle aynı olduğunu kontrol eder (--check).
import { readFileSync, writeFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const input = fileURLToPath(new URL('../src/api/openapi.json', import.meta.url))
const output = fileURLToPath(new URL('../src/api/types.gen.ts', import.meta.url))
const check = process.argv.includes('--check')

const document = JSON.parse(readFileSync(input, 'utf8'))
const schemas = document.components?.schemas ?? {}

const refName = (ref) => ref.replace('#/components/schemas/', '')
const isIdentifier = (name) => /^[A-Za-z_$][A-Za-z0-9_$]*$/.test(name)
const quote = (value) => `'${String(value).replaceAll('\\', '\\\\').replaceAll("'", "\\'")}'`
const needsParens = (type) => type.includes(' | ')

function typeOf(schema, indent) {
  if (!schema || Object.keys(schema).length === 0) return 'unknown'
  if (schema.$ref) return refName(schema.$ref)
  if (schema.oneOf) return schema.oneOf.map((s) => typeOf(s, indent)).join(' | ')
  if (schema.enum) return schema.enum.map(quote).join(' | ')

  const types = Array.isArray(schema.type) ? schema.type : [schema.type]
  return types
    .map((type) => {
      switch (type) {
        case 'null':
          return 'null'
        case 'string':
          return 'string'
        case 'integer':
        case 'number':
          return 'number'
        case 'boolean':
          return 'boolean'
        case 'array': {
          const item = typeOf(schema.items, indent)
          return needsParens(item) ? `(${item})[]` : `${item}[]`
        }
        case 'object':
        case undefined:
          return objectType(schema, indent)
        default:
          throw new Error(`Desteklenmeyen şema tipi: ${type}`)
      }
    })
    .join(' | ')
}

function objectType(schema, indent) {
  const properties = Object.entries(schema.properties ?? {})
  if (properties.length === 0) {
    return schema.additionalProperties ? `Record<string, ${typeOf(schema.additionalProperties, indent)}>` : 'Record<string, unknown>'
  }

  const required = new Set(schema.required ?? [])
  const inner = indent + '  '
  const lines = properties.map(([name, property]) => {
    const key = isIdentifier(name) ? name : quote(name)
    const optional = required.has(name) ? '' : '?'
    return `${inner}${key}${optional}: ${typeOf(property, inner)}`
  })
  return `{\n${lines.join('\n')}\n${indent}}`
}

const parts = [
  '// Bu dosya otomatik üretilir, elle değiştirmeyin.',
  '// Kaynak: src/api/openapi.json (backend API sözleşmesi) → npm run api:types',
  '',
]

for (const [name, schema] of Object.entries(schemas).sort(([a], [b]) => a.localeCompare(b, 'en'))) {
  if (schema.enum) {
    parts.push(`export const ${name}Values = [${schema.enum.map(quote).join(', ')}] as const`)
    parts.push(`export type ${name} = (typeof ${name}Values)[number]`)
  } else {
    const type = typeOf(schema, '')
    parts.push(type.startsWith('{') ? `export interface ${name} ${type}` : `export type ${name} = ${type}`)
  }
  parts.push('')
}

const content = parts.join('\n')

if (check) {
  let current = ''
  try {
    current = readFileSync(output, 'utf8').replaceAll('\r\n', '\n')
  } catch {
    // dosya yoksa aşağıda hata verilir
  }
  if (current !== content) {
    console.error('src/api/types.gen.ts API sözleşmesiyle uyumsuz. "npm run api:types" çalıştırıp sonucu commit edin.')
    process.exit(1)
  }
  console.log('API tipleri güncel.')
} else {
  writeFileSync(output, content)
  console.log(`API tipleri üretildi: ${Object.keys(schemas).length} şema → src/api/types.gen.ts`)
}
