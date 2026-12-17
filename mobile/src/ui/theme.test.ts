import { describe, expect, it } from '@jest/globals'
import { readFileSync } from 'fs'
import { join } from 'path'
import { coresClaras, coresEscuras, type Cores } from './theme'

// KAN-41: o app e o painel web usam a mesma paleta Azul petróleo. Este teste
// lê web/src/styles/tokens.css e confere que cada cor compartilhada do app é
// igual ao papel correspondente do web, no claro e no escuro. Se mudar uma
// cor, mude nos dois lados (docs/project/DESIGN.md, seção 12).

const CSS = readFileSync(join(__dirname, '..', '..', '..', 'web', 'src', 'styles', 'tokens.css'), 'utf8')

/** Variáveis do primeiro bloco CSS cujo seletor bate exatamente. */
function bloco(seletor: string): Record<string, string> {
  const inicio = CSS.indexOf(`${seletor} {`)
  if (inicio < 0) throw new Error(`Bloco ${seletor} não encontrado em tokens.css`)
  const corpo = CSS.slice(inicio, CSS.indexOf('}', inicio))
  const vars: Record<string, string> = {}
  for (const [, nome, valor] of corpo.matchAll(/--([\w-]+):\s*([^;]+);/g)) vars[nome] = valor.trim().toUpperCase()
  return vars
}

// Papel do app -> variável do web. Tokens só do app (ink4, line2, brandLine,
// hero*) não entram: o web não tem equivalente.
const PAPEIS: Partial<Record<keyof Cores, string>> = {
  bg: 'shell',
  surface: 'surface',
  surface2: 'hover',
  ink: 'ink',
  ink2: 'ink-2',
  ink3: 'ink-3',
  line: 'line',
  brand: 'brand',
  onBrand: 'brand-ink',
  brandSoft: 'selected',
  brandInk: 'brand-hover',
  good: 'ok-ink',
  goodSoft: 'ok-bg',
  warn: 'warn-ink',
  warnSoft: 'warn-bg',
  bad: 'neg-ink',
  badSoft: 'neg-bg',
}

describe('paleta do app igual à do web (tokens.css)', () => {
  const casos: [string, Cores, Record<string, string>][] = [
    ['claro', coresClaras, bloco('[data-palette="petroleo"]')],
    ['escuro', coresEscuras, bloco('[data-palette="petroleo"][data-mode="dark"]')],
  ]

  it.each(casos)('modo %s', (_modo, cores, web) => {
    for (const [app, css] of Object.entries(PAPEIS) as [keyof Cores, string][]) {
      expect({ papel: app, cor: cores[app].toUpperCase() }).toEqual({ papel: app, cor: web[css] })
    }
  })

  it('os dois modos têm as mesmas chaves', () => {
    expect(Object.keys(coresEscuras).sort()).toEqual(Object.keys(coresClaras).sort())
  })
})
