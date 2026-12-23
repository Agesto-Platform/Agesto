import { View, Text, Pressable, Linking } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { criarEstilos, radius, space, font, useCores } from './theme'
import { urlNavegacao } from '@/features/rota/montarRota'
import { linkWhatsApp } from '@/lib/whatsapp'
import type { AgendaItem } from '@/types/api'

function hora(iso: string | null): string {
  if (!iso) return '--:--'
  const d = new Date(iso)
  return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`
}

/**
 * Linha grande de agenda. `highlight` = próximo atendimento. `naLista` tira a
 * moldura para o cartão entrar num painel com divisórias (`divisoria` desenha
 * a linha de baixo). Tocar no cartão
 * abre a conclusão (`onPress`); o botão da direita abre a navegação até o
 * cliente quando há endereço completo, e o do WhatsApp abre a conversa com o
 * cliente quando o telefone serve (DEC-56).
 */
export function JobCard({
  item,
  highlight = false,
  onPress,
  etiqueta,
  naLista = false,
  divisoria = false,
}: {
  item: AgendaItem
  highlight?: boolean
  onPress?: () => void
  etiqueta?: string | null
  naLista?: boolean
  divisoria?: boolean
}) {
  const styles = useEstilos()
  const cores = useCores()
  const whatsapp = linkWhatsApp(item.clienteTelefone)
  return (
    <View style={[styles.job, highlight && styles.next, naLista && styles.naLista, divisoria && styles.divisoria]}>
      <Pressable
        onPress={onPress}
        disabled={!onPress}
        accessibilityRole={onPress ? 'button' : undefined}
        accessibilityLabel={onPress ? `Concluir atendimento de ${item.clienteNome}` : undefined}
        style={({ pressed }) => [styles.main, pressed && { opacity: 0.7 }]}
      >
      <View style={styles.time}>
        <Text style={styles.timeH}>{hora(item.dataAgendada)}</Text>
      </View>
      <View style={styles.body}>
        <Text style={styles.title} numberOfLines={1}>
          {item.resumo}
        </Text>
        <Text style={styles.client}>{item.clienteNome}</Text>
        {item.enderecoResumo && (
          <View style={styles.addrRow}>
            <Ionicons name="location-outline" size={13} color={cores.ink4} />
            <Text style={styles.addr} numberOfLines={1}>
              {item.enderecoResumo}
            </Text>
          </View>
        )}
        {etiqueta ? (
          <View style={styles.etiqueta}>
            <Text style={styles.etiquetaText}>{etiqueta}</Text>
          </View>
        ) : (
          highlight && (
            <View style={styles.badge}>
              <Text style={styles.badgeText}>Iniciar agora</Text>
            </View>
          )
        )}
      </View>
      </Pressable>
      {whatsapp && (
        <Pressable
          onPress={() => Linking.openURL(whatsapp)}
          accessibilityRole="button"
          accessibilityLabel={`WhatsApp de ${item.clienteNome}`}
          style={({ pressed }) => [styles.go, pressed && { opacity: 0.8 }]}
        >
          <Ionicons name="logo-whatsapp" size={19} color={cores.brandInk} />
        </Pressable>
      )}
      {item.enderecoCompleto ? (
        <Pressable
          onPress={() => Linking.openURL(urlNavegacao(item.enderecoCompleto!))}
          accessibilityRole="button"
          accessibilityLabel={`Ir até ${item.clienteNome}`}
          style={({ pressed }) => [styles.go, pressed && { opacity: 0.8 }]}
        >
          <Ionicons name="navigate" size={18} color={cores.brandInk} />
        </Pressable>
      ) : (
        <View style={styles.go}>
          <Ionicons name="chevron-forward" size={19} color={cores.brandInk} />
        </View>
      )}
    </View>
  )
}

const useEstilos = criarEstilos((cores) => ({
  job: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(3.5),
    backgroundColor: cores.surface,
    borderWidth: 1,
    borderColor: cores.line,
    borderRadius: radius.card,
    padding: space(3.5),
  },
  naLista: { borderWidth: 0, borderRadius: 0 },
  divisoria: { borderBottomWidth: 1, borderBottomColor: cores.line2 },
  main: { flex: 1, flexDirection: 'row', alignItems: 'center', gap: space(3.5) },
  next: { borderColor: cores.brandLine },
  time: { width: 52, alignItems: 'center' },
  timeH: { fontSize: 18, fontFamily: font.semibold, color: cores.ink },
  body: { flex: 1, gap: space(1) },
  title: { fontSize: 15.5, fontFamily: font.semibold, color: cores.ink },
  client: { fontFamily: font.regular, fontSize: 14, color: cores.ink2 },
  addrRow: { flexDirection: 'row', alignItems: 'center', gap: space(1.5) },
  addr: { fontFamily: font.regular, flex: 1, fontSize: 13, color: cores.ink3 },
  badge: { marginTop: space(1), backgroundColor: cores.brand, borderRadius: radius.pill, paddingHorizontal: space(2.25), paddingVertical: space(1), alignSelf: 'flex-start' },
  badgeText: { color: cores.onBrand, fontSize: 11.5, fontFamily: font.semibold },
  etiqueta: { marginTop: space(1), backgroundColor: cores.surface2, borderRadius: radius.pill, paddingHorizontal: space(2.25), paddingVertical: space(1), alignSelf: 'flex-start' },
  etiquetaText: { color: cores.ink2, fontSize: 11.5, fontFamily: font.semibold },
  go: { width: 40, height: 40, borderRadius: radius.sm, backgroundColor: cores.brandSoft, alignItems: 'center', justifyContent: 'center' },
}))
