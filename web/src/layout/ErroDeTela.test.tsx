import { lazy, Suspense } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Link, MemoryRouter, Route, Routes } from 'react-router-dom'
import { BarreiraDaRota, BarreiraDeErro } from './ErroDeTela'
import { falhaAoCarregarTela } from '../lib/novaVersao'
import { AvisoNovaVersao } from './AvisoNovaVersao'

function Quebra({ erro }: { erro: Error }): never {
  throw erro
}

const erroDeCarga = () => new TypeError('Failed to fetch dynamically imported module: https://agesto.pages.dev/assets/AgendaPage-abc123.js')

describe('falhaAoCarregarTela', () => {
  it('reconhece as mensagens dos navegadores e do Vite', () => {
    expect(falhaAoCarregarTela(erroDeCarga())).toBe(true)
    expect(falhaAoCarregarTela(new TypeError('error loading dynamically imported module'))).toBe(true)
    expect(falhaAoCarregarTela(new TypeError('Importing a module script failed.'))).toBe(true)
    expect(falhaAoCarregarTela(new Error('Unable to preload CSS for /assets/x.css'))).toBe(true)
    expect(falhaAoCarregarTela(new Error('Cannot read properties of undefined'))).toBe(false)
  })
})

describe('BarreiraDeErro', () => {
  beforeEach(() => {
    // O React registra no console o erro que a barreira pegou; aqui é esperado.
    vi.spyOn(console, 'error').mockImplementation(() => undefined)
  })
  afterEach(() => vi.restoreAllMocks())

  it('mostra a tela de erro com Recarregar quando a tela quebra', async () => {
    const recarregar = vi.fn()
    render(
      <BarreiraDeErro recarregar={recarregar}>
        <Quebra erro={new Error('x is undefined')} />
      </BarreiraDeErro>,
    )
    expect(screen.getByRole('alert')).toHaveTextContent('Algo deu errado nesta tela.')
    await userEvent.click(screen.getByRole('button', { name: 'Recarregar' }))
    expect(recarregar).toHaveBeenCalledTimes(1)
  })

  it('explica quando o arquivo da tela não carregou', () => {
    render(
      <BarreiraDeErro recarregar={vi.fn()}>
        <Quebra erro={erroDeCarga()} />
      </BarreiraDeErro>,
    )
    expect(screen.getByRole('alert')).toHaveTextContent('Não foi possível abrir esta tela.')
  })

  it('ao trocar de rota, a tela de erro some', async () => {
    render(
      <MemoryRouter initialEntries={['/quebrada']}>
        <Link to="/clientes">Clientes</Link>
        <BarreiraDaRota>
          <Routes>
            <Route path="/quebrada" element={<Quebra erro={new Error('falhou')} />} />
            <Route path="/clientes" element={<p>Lista de clientes</p>} />
          </Routes>
        </BarreiraDaRota>
      </MemoryRouter>,
    )
    expect(screen.getByRole('alert')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('link', { name: 'Clientes' }))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByText('Lista de clientes')).toBeInTheDocument()
  })
})

describe('tela sob demanda que sumiu com a publicação nova (UX-02)', () => {
  let script: HTMLScriptElement
  beforeEach(() => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined)
    // O aviso só confere versão quando a página carregou arquivos de /assets/ (build publicado).
    script = document.createElement('script')
    script.setAttribute('src', '/assets/index-antigo.js')
    document.head.appendChild(script)
  })
  afterEach(() => {
    script.remove()
    vi.restoreAllMocks()
  })

  it('mostra o erro no lugar da tela e mantém o aviso de nova versão', async () => {
    const TelaQueSumiu = lazy(async () => {
      // A busca do arquivo leva um tempo: o aviso já está montado quando ela falha.
      await new Promise((r) => setTimeout(r, 0))
      // O Vite avisa a janela antes de o import falhar.
      window.dispatchEvent(new Event('vite:preloadError'))
      throw erroDeCarga()
    })
    render(
      <MemoryRouter>
        <p>Menu do painel</p>
        <BarreiraDaRota>
          <Suspense fallback={null}>
            <TelaQueSumiu />
          </Suspense>
        </BarreiraDaRota>
        <AvisoNovaVersao recarregar={vi.fn()} />
      </MemoryRouter>,
    )
    expect(await screen.findByRole('alert')).toHaveTextContent('Não foi possível abrir esta tela.')
    expect(screen.getByText('Menu do painel')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Nova versão do Agesto disponível.')
  })
})
