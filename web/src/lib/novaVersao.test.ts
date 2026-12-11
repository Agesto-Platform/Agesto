import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, renderHook } from '@testing-library/react'
import { assetsDoHtml, useNovaVersao } from './novaVersao'

const html = (js: string, css: string) => `<!doctype html><html><head>
  <script src="/tema.js"></script>
  <script type="module" crossorigin src="/assets/${js}"></script>
  <link rel="icon" href="/favicon.svg">
  <link rel="stylesheet" crossorigin href="/assets/${css}">
</head><body><div id="root"></div></body></html>`

describe('assetsDoHtml', () => {
  it('lista só os arquivos de /assets/, em ordem fixa', () => {
    expect(assetsDoHtml(html('index-a1.js', 'index-c1.css'))).toBe('/assets/index-a1.js|/assets/index-c1.css')
  })

  it('devolve vazio no index.html de dev, que não tem /assets/', () => {
    expect(assetsDoHtml('<script type="module" src="/src/main.tsx"></script>')).toBe('')
  })
})

describe('useNovaVersao', () => {
  let publicado: string

  beforeEach(() => {
    vi.useFakeTimers()
    document.head.innerHTML = '<script type="module" src="/assets/index-a1.js"></script><link rel="stylesheet" href="/assets/index-c1.css">'
    publicado = html('index-a1.js', 'index-c1.css')
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => new Response(publicado, { status: 200 })),
    )
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
    document.head.innerHTML = ''
  })

  async function passar(ms: number) {
    await act(async () => {
      await vi.advanceTimersByTimeAsync(ms)
    })
  }

  it('não avisa enquanto a versão publicada é a mesma', async () => {
    const { result } = renderHook(() => useNovaVersao(1000))
    await passar(1000)
    expect(fetch).toHaveBeenCalledWith('/', expect.objectContaining({ cache: 'no-store' }))
    expect(result.current).toBe(false)
  })

  it('avisa quando o index.html publicado aponta para outros arquivos', async () => {
    const { result } = renderHook(() => useNovaVersao(1000))
    publicado = html('index-b2.js', 'index-c1.css')
    await passar(1000)
    expect(result.current).toBe(true)
  })

  it('para de conferir depois de avisar', async () => {
    renderHook(() => useNovaVersao(1000))
    publicado = html('index-b2.js', 'index-c1.css')
    await passar(1000)
    await passar(3000)
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('ignora falha de rede e resposta de erro', async () => {
    vi.mocked(fetch).mockRejectedValueOnce(new TypeError('offline')).mockResolvedValueOnce(new Response('', { status: 503 }))
    const { result } = renderHook(() => useNovaVersao(1000))
    await passar(2000)
    expect(result.current).toBe(false)
  })

  it('avisa quando uma tela carregada sob demanda falha (arquivo da versão antiga sumiu)', async () => {
    const { result } = renderHook(() => useNovaVersao(1000))
    act(() => {
      window.dispatchEvent(new Event('vite:preloadError'))
    })
    expect(result.current).toBe(true)
  })

  it('confere quando a janela volta ao foco, sem repetir em sequência', async () => {
    const { result } = renderHook(() => useNovaVersao(60_000))
    publicado = html('index-b2.js', 'index-c1.css')
    await act(async () => {
      window.dispatchEvent(new Event('focus'))
      window.dispatchEvent(new Event('online'))
      await vi.advanceTimersByTimeAsync(0)
    })
    expect(fetch).toHaveBeenCalledTimes(1)
    expect(result.current).toBe(true)
  })

  it('em dev (sem /assets/ na página) não confere nada', async () => {
    document.head.innerHTML = '<script type="module" src="/src/main.tsx"></script>'
    const { result } = renderHook(() => useNovaVersao(1000))
    await passar(3000)
    expect(fetch).not.toHaveBeenCalled()
    expect(result.current).toBe(false)
  })
})
