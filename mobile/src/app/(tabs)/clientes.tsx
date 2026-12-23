import { useCallback, useState } from 'react'
import { View, Text, Pressable, ScrollView } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { useRouter, useFocusEffect } from 'expo-router'
import { Screen } from '@/ui/Screen'
import { criarEstilos, radius, space, font, useCores } from '@/ui/theme'
import { db } from '@/db/instance'
import { CampoBusca } from '@/ui/CampoBusca'
import { combinaBusca } from '@/features/busca/busca'
import { cpfValido } from '@/features/clientes/validateCliente'

interface Row {
  key: string
  nome: string
  sub: string
  /** uuid do cliente ainda não enviado (toque para corrigir); null quando já está no servidor. */
  pendente: string | null
  cpfInvalido: boolean
}

export default function Clientes() {
  const styles = useEstilos()
  const cores = useCores()
  const router = useRouter()
  const [rows, setRows] = useState<Row[]>([])
  const [busca, setBusca] = useState('')
  const visiveis = rows.filter((r) => combinaBusca(busca, r.nome, r.sub))

  useFocusEffect(
    useCallback(() => {
      let active = true
      ;(async () => {
        const [ref, pend] = await Promise.all([db.getClientes(), db.getPendingClientes()])
        if (!active) return
        setRows([
          ...pend.filter((c) => c.syncedAt === null).map((c) => ({
            key: `p${c.uuid}`, nome: c.nome, sub: c.telefone ?? c.cpf, pendente: c.uuid, cpfInvalido: !cpfValido(c.cpf),
          })),
          ...ref.map((c) => ({ key: `r${c.id}`, nome: c.nome, sub: c.telefone ?? c.cidade ?? c.cpf, pendente: null, cpfInvalido: false })),
        ])
      })()
      return () => {
        active = false
      }
    }, []),
  )

  return (
    <Screen>
      <View style={styles.header}>
        <Text style={styles.title}>Clientes</Text>
        <Pressable onPress={() => router.push('/cliente-novo')} style={({ pressed }) => [styles.novo, pressed && { opacity: 0.9 }]}>
          <Ionicons name="add" size={18} color={cores.onBrand} />
          <Text style={styles.novoText}>Novo</Text>
        </Pressable>
      </View>
      {rows.length > 0 && (
        <View style={styles.busca}>
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Buscar por nome, telefone ou cidade" />
        </View>
      )}

      <ScrollView contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
        {visiveis.map((r) => (
          // Ainda não enviado: toque para corrigir (ex.: CPF que o servidor recusou).
          <Pressable
            key={r.key}
            onPress={r.pendente ? () => router.push(`/cliente-novo?editar=${r.pendente}`) : undefined}
            disabled={!r.pendente}
            accessibilityRole={r.pendente ? 'button' : undefined}
            accessibilityLabel={r.pendente ? `Corrigir cliente ${r.nome}` : undefined}
            style={({ pressed }) => [styles.row, pressed && { opacity: 0.7 }]}
          >
            <View style={styles.avatar}>
              <Text style={styles.avatarText}>{r.nome.charAt(0).toUpperCase()}</Text>
            </View>
            <View style={{ flex: 1 }}>
              <Text style={styles.rowName}>{r.nome}</Text>
              <Text style={styles.rowSub}>{r.sub}</Text>
            </View>
            {r.cpfInvalido ? (
              <View style={[styles.badge, styles.badgeBad]}>
                <Text style={[styles.badgeText, styles.badgeBadText]}>CPF inválido</Text>
              </View>
            ) : (
              r.pendente && (
                <View style={styles.badge}>
                  <Text style={styles.badgeText}>não enviado</Text>
                </View>
              )
            )}
          </Pressable>
        ))}
        {rows.length === 0 && <Text style={styles.empty}>Nenhum cliente ainda.</Text>}
        {rows.length > 0 && visiveis.length === 0 && (
          <Text style={styles.empty}>Nenhum cliente encontrado para “{busca.trim()}”.</Text>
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
  novo: { flexDirection: 'row', alignItems: 'center', gap: space(1.5), backgroundColor: cores.brand, borderRadius: radius.sm, paddingHorizontal: space(3), paddingVertical: space(2) },
  novoText: { color: cores.onBrand, fontFamily: font.semibold, fontSize: 13.5 },
  busca: { paddingHorizontal: space(4), paddingTop: space(3) },

  body: { padding: space(4), gap: space(2.5) },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(3),
    backgroundColor: cores.surface,
    borderWidth: 1,
    borderColor: cores.line,
    borderRadius: radius.sm,
    padding: space(3.5),
  },
  avatar: { width: 38, height: 38, borderRadius: radius.pill, backgroundColor: cores.brandSoft, alignItems: 'center', justifyContent: 'center' },
  avatarText: { color: cores.brandInk, fontFamily: font.semibold, fontSize: 15 },
  rowName: { fontSize: 15, fontFamily: font.semibold, color: cores.ink },
  rowSub: { fontFamily: font.regular, fontSize: 12.5, color: cores.ink3, marginTop: 2 },
  badge: { backgroundColor: cores.warnSoft, borderRadius: radius.pill, paddingHorizontal: space(2.25), paddingVertical: space(1) },
  badgeText: { color: cores.warn, fontSize: 11, fontFamily: font.semibold },
  badgeBad: { backgroundColor: cores.badSoft },
  badgeBadText: { color: cores.bad },
  empty: { fontFamily: font.regular, fontSize: 13, color: cores.ink3, textAlign: 'center', marginTop: space(6) },
}))
