import { StyleSheet, useColorScheme } from 'react-native'

/**
 * Design tokens do app do agente (mobile), tema claro e escuro (KAN-41).
 *
 * Paleta Azul petróleo (#1D4E6B), a mesma do painel web: os valores seguem os
 * papéis de `web/src/styles/tokens.css` (`[data-palette="petroleo"]`), e o
 * teste `theme.test.ts` confere que os dois não se desalinham. Uma cor só para
 * agir (`brand`, com `onBrand` por cima); o resto são cinzas e o próprio
 * petróleo em transparência: `brandSoft` para fundos selecionados e
 * `brandLine` para bordas. Verde, âmbar e vermelho aparecem só em selos e
 * avisos de estado. Texto em `ink`..`ink3` passa AA (4.5:1) sobre `bg` e
 * `surface` nos dois modos; `ink4` é só para ícones e placeholder.
 *
 * O modo segue o sistema do aparelho (`userInterfaceStyle: automatic`).
 */
export type Cores = {
  /** Fundo das telas (web: --shell). */
  bg: string
  /** Cartões, cabeçalhos e barra de abas (web: --surface). */
  surface: string
  /** Campos e áreas recuadas (web: --hover). */
  surface2: string

  ink: string
  ink2: string
  ink3: string
  /** Só ícones e placeholder (só no app). */
  ink4: string

  line: string
  /** Divisória mais leve que `line` (só no app). */
  line2: string

  brand: string
  /** Texto e ícone sobre `brand` (web: --brand-ink). */
  onBrand: string
  /** Fundo selecionado (web: --selected). */
  brandSoft: string
  /** Borda em petróleo (só no app). */
  brandLine: string
  /** Texto em petróleo sobre fundo claro (web: --brand-hover). */
  brandInk: string

  /** Área grande pintada com a marca, como o cartão "Registrar" (só no app). */
  hero: string
  /** Texto sobre `hero`. */
  onHero: string
  /** Texto secundário sobre `hero`. */
  onHeroSoft: string
  /** Botão translúcido sobre `hero`. */
  heroControl: string

  good: string
  goodSoft: string
  warn: string
  warnSoft: string
  bad: string
  badSoft: string
}

export const coresClaras: Cores = {
  bg: '#F8F9FA',
  surface: '#FFFFFF',
  surface2: '#F1F3F5',

  ink: '#141F29',
  ink2: '#3A4753',
  ink3: '#5D6974',
  ink4: '#8A949C',

  line: '#E3E8EC',
  line2: '#EEF1F3',

  brand: '#1D4E6B',
  onBrand: '#FFFFFF',
  brandSoft: '#ECF1F5',
  brandLine: '#D2DCE1',
  brandInk: '#163E56',

  hero: '#1D4E6B',
  onHero: '#FFFFFF',
  onHeroSoft: 'rgba(255,255,255,0.82)',
  heroControl: 'rgba(255,255,255,0.14)',

  good: '#2B6E50',
  goodSoft: '#EAF3EE',
  warn: '#8A5A10',
  warnSoft: '#F8F0E1',
  bad: '#A8352E',
  badSoft: '#FBECEA',
}

export const coresEscuras: Cores = {
  bg: '#0E171F',
  surface: '#121C24',
  surface2: '#1B2A35',

  ink: '#EEF2F5',
  ink2: '#B3C0CB',
  ink3: '#8A97A1',
  ink4: '#5E6B75',

  line: '#1F2E3A',
  line2: '#19252F',

  brand: '#8DB6D0',
  onBrand: '#071722',
  brandSoft: '#1D3344',
  brandLine: '#2C4A5E',
  brandInk: '#A9C9DD',

  // No escuro, a marca clara em área grande ofusca: o cartão usa o petróleo
  // escuro (o --brand-soft do web) com texto claro.
  hero: '#17324A',
  onHero: '#EEF2F5',
  onHeroSoft: 'rgba(238,242,245,0.78)',
  heroControl: 'rgba(238,242,245,0.12)',

  good: '#9FD8BC',
  goodSoft: '#123327',
  warn: '#F0C878',
  warnSoft: '#3A2E16',
  bad: '#F7A9A6',
  badSoft: '#43181A',
}

export type Modo = 'claro' | 'escuro'

export function useModo(): Modo {
  return useColorScheme() === 'dark' ? 'escuro' : 'claro'
}

/** Cores do modo atual, para uso direto no JSX (ícones, indicadores). */
export function useCores(): Cores {
  return useModo() === 'escuro' ? coresEscuras : coresClaras
}

/**
 * Cria os estilos da tela para os dois modos uma vez só (no carregamento do
 * módulo) e devolve um hook que escolhe o do modo atual:
 *
 *   const useEstilos = criarEstilos((cores) => ({ titulo: { color: cores.ink } }))
 *   // no componente: const styles = useEstilos()
 */
type EstilosBase = Parameters<typeof StyleSheet.create>[0]

export function criarEstilos<T extends EstilosBase>(fabrica: (cores: Cores) => T): () => Readonly<T> {
  const claro = StyleSheet.create(fabrica(coresClaras))
  const escuro = StyleSheet.create(fabrica(coresEscuras))
  return function useEstilos() {
    return useModo() === 'escuro' ? escuro : claro
  }
}

/**
 * Geist, a mesma fonte do painel web. Cada peso é uma família própria: no
 * Android `fontWeight` não escolhe o arquivo da fonte, então os estilos usam
 * `fontFamily: font.<peso>` em vez de `fontWeight`.
 */
export const font = {
  regular: 'Geist_400Regular',
  medium: 'Geist_500Medium',
  semibold: 'Geist_600SemiBold',
  bold: 'Geist_700Bold',
} as const

export const radius = {
  card: 16,
  sm: 12,
  pill: 999,
} as const

/** Escala de espaçamento base 4. */
export const space = (n: number): number => n * 4
