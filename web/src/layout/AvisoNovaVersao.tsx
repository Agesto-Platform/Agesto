import { useState } from 'react'
import { Button, IconButton } from '../components/ui'
import { Icon } from '../components/Icon'
import { useNovaVersao } from '../lib/novaVersao'

/**
 * Aviso fixo no rodapé quando sai uma versão nova do painel. Recarregar fica
 * com quem usa, para não perder um formulário pela metade.
 */
export function AvisoNovaVersao({ recarregar = () => window.location.reload() }: { recarregar?: () => void }) {
  const disponivel = useNovaVersao()
  const [fechado, setFechado] = useState(false)
  if (!disponivel || fechado) return null
  return (
    <div className="aviso-versao" role="status">
      <Icon name="sparkle" className="sm" />
      <span>Nova versão do Agesto disponível.</span>
      <Button size="sm" variant="primary" onClick={recarregar}>
        Recarregar
      </Button>
      <IconButton className="aviso-versao-fechar" aria-label="Fechar aviso" onClick={() => setFechado(true)}>
        <Icon name="x" className="sm" />
      </IconButton>
    </div>
  )
}
