import { useCallback, useState } from 'react'
import { View, Text, Pressable, ScrollView } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { useRouter, useFocusEffect } from 'expo-router'
import { Screen } from '@/ui/Screen'
import { useAoSincronizar } from '@/sync/automatica'
import { criarEstilos, radius, space, font, useCores, type Cores } from '@/ui/theme'
import { db } from '@/db/instance'
import { getRecusas } from '@/sync/sync'
import { montarLinhas, type Row } from '@/features/atendimentos/historico'
import type { StatusAtendimento } from '@/types/api'

// Papéis de cor do tema (a cor sai de useCores, para acompanhar o modo).
const STATUS: Record<StatusAtendimento, { label: string; fg: keyof Cores; bg: keyof Cores }> = {
  Concluido: { label: 'Concluído', fg: 'good', bg: 'goodSoft' },
  Pendente: { label: 'Pendente', fg: 'warn', bg: 'warnSoft' },
  Cancelado: { label: 'Cancelado', fg: 'bad', bg: 'badSoft' },
}

export default function Atendimentos() {
  const styles = useEstilos()
  const cores = useCores()
  const router = useRouter()
  const [rows, setRows] = useState<Row[]>([])

  const carregar = useCallback(async (ativo: () => boolean = () => true) => {
    const [atends, historico, clientes, pend, recusas] = await Promise.all([
      db.getAtendimentos(),
      db.getHistorico(),
      db.getClientes(),
      db.getPendingClientes(),
      getRecusas(db),
    ])
    if (!ativo()) return
    setRows(montarLinhas({ locais: atends, historico, clientes, clientesPendentes: pend, recusas }))
  }, [])

  useAoSincronizar(carregar)
  useFocusEffect(
    useCallback(() => {
      let active = true
      void carregar(() => active)
      return () => {
        active = false
      }
    }, [carregar]),
  )

  return (
    <Screen>
      <View style={styles.header}>
        <View>
          <Text style={styles.title}>Atendimentos</Text>
          <Text style={styles.sub}>Seus últimos 30 dias</Text>
        </View>
        <Pressable
          onPress={() => router.push('/registrar')}
          style={({ pressed }) => [styles.novo, pressed && { opacity: 0.9 }]}
        >
          <Ionicons name="add" size={18} color={cores.onBrand} />
          <Text style={styles.novoText}>Registrar</Text>
        </Pressable>
      </View>

      <ScrollView contentContainerStyle={styles.body}>
        {rows.map((r) => {
          const s = STATUS[r.status]
          // Ainda não enviado: toque para corrigir ou excluir.
          return (
            <Pressable
              key={r.key}
              onPress={r.pending ? () => router.push(`/registrar?editar=${r.key}`) : undefined}
              disabled={!r.pending}
              accessibilityRole={r.pending ? 'button' : undefined}
              accessibilityLabel={
                r.pending ? `Corrigir atendimento de ${r.cliente}${r.motivo ? `. Não aceito: ${r.motivo}` : ''}` : undefined
              }
              style={({ pressed }) => [styles.row, pressed && { opacity: 0.7 }]}
            >
              <View style={{ flex: 1, gap: space(1) }}>
                <Text style={styles.rowName}>{r.cliente}</Text>
                <Text style={styles.rowSub}>
                  {r.data} · {r.itens} {r.itens === 1 ? 'item' : 'itens'}
                </Text>
                {r.motivo && (
                  <View style={styles.motivo}>
                    <Ionicons name="alert-circle" size={14} color={cores.bad} style={{ marginTop: 1 }} />
                    <Text style={styles.motivoText}>{r.motivo}</Text>
                  </View>
                )}
              </View>
              <View style={styles.tags}>
                <View style={[styles.statusPill, { backgroundColor: cores[s.bg] }]}>
                  <Text style={[styles.statusText, { color: cores[s.fg] }]}>{s.label}</Text>
                </View>
                {r.pending && (
                  <View style={styles.pendingPill}>
                    <Ionicons name="cloud-upload-outline" size={12} color={cores.warn} />
                    <Text style={styles.pendingText}>não enviado</Text>
                  </View>
                )}
              </View>
              {r.pending && <Ionicons name="chevron-forward" size={18} color={cores.ink4} />}
            </Pressable>
          )
        })}
        {rows.length === 0 && (
          <Text style={styles.empty}>Nenhum atendimento nos últimos 30 dias.</Text>
        )}
      </ScrollView>
    </Screen>
  )
}

const useEstilos = criarEstilos((cores) => ({
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingHorizontal: space(4),
    paddingVertical: space(3.5),
    borderBottomWidth: 1,
    borderBottomColor: cores.line2,
    backgroundColor: cores.surface,
  },
  title: { fontSize: 22, fontFamily: font.semibold, color: cores.ink, letterSpacing: -0.3 },
  sub: { fontFamily: font.regular, fontSize: 12, color: cores.ink3, marginTop: 1 },
  novo: { flexDirection: 'row', alignItems: 'center', gap: space(1.5), backgroundColor: cores.brand, borderRadius: radius.sm, paddingHorizontal: space(3), paddingVertical: space(2) },
  novoText: { color: cores.onBrand, fontFamily: font.semibold, fontSize: 13.5 },

  body: { padding: space(4), gap: space(2.5) },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(3),
    backgroundColor: cores.surface,
    borderWidth: 1,
    borderColor: cores.line,
    borderRadius: radius.sm,
    padding: space(3.75),
  },
  rowName: { fontSize: 15, fontFamily: font.semibold, color: cores.ink },
  rowSub: { fontFamily: font.regular, fontSize: 12.5, color: cores.ink3 },
  motivo: { flexDirection: 'row', alignItems: 'flex-start', gap: space(1.5), marginTop: space(0.5) },
  motivoText: { fontFamily: font.regular, flex: 1, fontSize: 12.5, lineHeight: 17, color: cores.bad },
  tags: { alignItems: 'flex-end', gap: space(1.5) },
  statusPill: { borderRadius: radius.pill, paddingHorizontal: space(2.5), paddingVertical: space(1) },
  statusText: { fontSize: 11.5, fontFamily: font.semibold },
  pendingPill: { flexDirection: 'row', alignItems: 'center', gap: space(1), backgroundColor: cores.warnSoft, borderRadius: radius.pill, paddingHorizontal: space(2), paddingVertical: space(0.75) },
  pendingText: { color: cores.warn, fontSize: 10.5, fontFamily: font.semibold },

  empty: { fontFamily: font.regular, fontSize: 13, color: cores.ink3, textAlign: 'center', marginTop: space(6) },
}))
