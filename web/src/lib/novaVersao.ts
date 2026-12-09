import { useEffect, useState } from 'react'

/**
 * Aviso de nova versão do painel. Cada publicação na Cloudflare gera arquivos
 * com nomes novos em /assets/ (o nome leva o hash do conteúdo). A página aberta
 * guarda os nomes com que carregou e, de tempos em tempos, baixa o index.html
 * publicado: se os nomes mudaram, saiu uma versão nova.
 */

const INTERVALO_MS = 5 * 60 * 1000

/**
 * `true` quando o erro é o arquivo de uma tela que não carregou: rede caiu ou
 * saiu uma publicação nova e o arquivo antigo sumiu. Cada navegador escreve de
 * um jeito (Chrome, Firefox, Safari e o preload do Vite).
 */
export function falhaAoCarregarTela(erro: unknown): boolean {
  const msg = erro instanceof Error ? erro.message : String(erro)
  return /dynamically imported module|module script failed|unable to preload/i.test(msg)
}

/** Os arquivos de /assets/ (scripts e estilos) que um documento carrega, em ordem fixa. */
export function assetsDoDocumento(doc: Document): string {
  const urls = [
    ...Array.from(doc.querySelectorAll<HTMLScriptElement>('script[src]'), (s) => s.getAttribute('src') ?? ''),
    ...Array.from(doc.querySelectorAll<HTMLLinkElement>('link[href]'), (l) => l.getAttribute('href') ?? ''),
  ]
  return urls
    .filter((url) => url.startsWith('/assets/'))
    .sort()
    .join('|')
}

/** O mesmo, a partir do texto de um index.html. */
export function assetsDoHtml(html: string): string {
  return assetsDoDocumento(new DOMParser().parseFromString(html, 'text/html'))
}

/**
 * `true` quando há uma versão publicada diferente da que está aberta.
 * Confere a cada 5 minutos e quando a aba volta a ficar visível. Em dev o
 * index.html não tem /assets/, então não confere nada.
 */
export function useNovaVersao(intervaloMs = INTERVALO_MS): boolean {
  const [disponivel, setDisponivel] = useState(false)

  useEffect(() => {
    const atual = assetsDoDocumento(document)
    if (!atual) return

    let parar = false
    const avisar = () => {
      parar = true
      setDisponivel(true)
    }

    async function verificar() {
      if (parar || document.visibilityState === 'hidden') return
      try {
        const resposta = await fetch('/', { cache: 'no-store', headers: { Accept: 'text/html' } })
        if (!resposta.ok) return
        const publicada = assetsDoHtml(await resposta.text())
        if (!parar && publicada && publicada !== atual) avisar()
      } catch {
        // Sem rede: tenta de novo na próxima vez.
      }
    }

    const aoVoltar = () => {
      if (document.visibilityState === 'visible') void verificar()
    }
    // Uma tela carregada sob demanda que sumiu com a publicação nova também é sinal de versão nova.
    const aoFalharCarga = () => avisar()

    const timer = setInterval(() => void verificar(), intervaloMs)
    document.addEventListener('visibilitychange', aoVoltar)
    window.addEventListener('vite:preloadError', aoFalharCarga)
    return () => {
      parar = true
      clearInterval(timer)
      document.removeEventListener('visibilitychange', aoVoltar)
      window.removeEventListener('vite:preloadError', aoFalharCarga)
    }
  }, [intervaloMs])

  return disponivel
}
