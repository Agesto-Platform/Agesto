import { useEffect, useRef, useState } from 'react'
import { Button, IconButton } from '../components/ui'
import { Icon } from '../components/Icon'
import { useNovaVersao } from '../lib/novaVersao'

/** Duração da saída do aviso; igual à animação `.aviso-versao[data-saindo]` em extras.css. */
const SAIDA_MS = 160

/** Espera antes de recarregar, para o "Recarregando…" chegar à tela. */
const PINTURA_MS = 40

type Estado = 'aberto' | 'recarregando' | 'saindo' | 'fechado'

/**
 * Aviso fixo no rodapé quando sai uma versão nova do painel. Recarregar fica
 * com quem usa, para não perder um formulário pela metade.
 */
export function AvisoNovaVersao({ recarregar = () => window.location.reload() }: { recarregar?: () => void }) {
  const disponivel = useNovaVersao()
  const [estado, setEstado] = useState<Estado>('aberto')
  const saida = useRef<ReturnType<typeof setTimeout>>(undefined)

  useEffect(() => () => clearTimeout(saida.current), [])

  if (!disponivel || estado === 'fechado') return null

  function aoRecarregar() {
    if (estado === 'recarregando') return
    // Mostra "Recarregando…" antes de a página sair: sem isso o clique parecia não pegar
    // enquanto o navegador baixava a versão nova.
    setEstado('recarregando')
    // Dois quadros de folga para pintar o estado novo; setTimeout e não requestAnimationFrame,
    // que o navegador segura com a aba em segundo plano.
    setTimeout(recarregar, PINTURA_MS)
  }

  function aoFechar() {
    const semAnimacao = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
    if (semAnimacao) return setEstado('fechado')
    setEstado('saindo')
    saida.current = setTimeout(() => setEstado('fechado'), SAIDA_MS)
  }

  const recarregando = estado === 'recarregando'
  return (
    <div className="aviso-versao" role="status" data-saindo={estado === 'saindo' || undefined}>
      <Icon name="sparkle" className="sm" />
      <span>{recarregando ? 'Abrindo a versão nova…' : 'Nova versão do Agesto disponível.'}</span>
      <Button size="sm" variant="primary" onClick={aoRecarregar} disabled={recarregando} aria-busy={recarregando}>
        {recarregando && <span className="aviso-versao-giro" aria-hidden="true" />}
        {recarregando ? 'Recarregando…' : 'Recarregar'}
      </Button>
      {!recarregando && (
        <IconButton className="aviso-versao-fechar" aria-label="Fechar aviso" onClick={aoFechar}>
          <Icon name="x" className="sm" />
        </IconButton>
      )}
    </div>
  )
}
