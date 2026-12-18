<script setup lang="ts">
import { watch } from 'vue'
import { NButton, NTag } from 'naive-ui'
import { useRouter, type RouteLocationRaw } from 'vue-router'
import { formatDate } from '@/format'
import type { InboxItem } from '@/inboxApi'
import { rememberTrail } from '@/inboxTrail'
import { verdictText, verdictType } from '@/relevance'

/** One page of inbox articles with the AI's verdict under each title. */
const props = defineProps<{
  items: InboxItem[]
  /** The inbox's filters, carried to the review screen and back. */
  query: Record<string, string>
}>()

const emit = defineEmits<{ dismiss: [item: InboxItem] }>()

const router = useRouter()

const review = (item: InboxItem): RouteLocationRaw => ({ path: `/review/${encodeURIComponent(item.articleId)}`, query: props.query })

// The list's order, so that after saving the review screen opens the article below (#36).
watch(
  () => props.items.map((i) => i.articleId),
  (ids) => rememberTrail(props.query, ids),
  { immediate: true },
)

// A click anywhere on the row opens the review form, as on the Vakalar list. Links and buttons keep their own action.
function open(item: InboxItem) {
  void router.push(review(item))
}
</script>

<template>
  <div class="table-wrap">
    <table class="inbox-table">
      <thead>
        <tr>
          <th>Başlık</th>
          <th>Kaynak</th>
          <th>Tarih</th>
          <th><span class="visually-hidden">İşlemler</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="item in items" :key="item.articleId" tabindex="0" @click="open(item)" @keydown.enter.self="open(item)">
          <td class="title">
            <a :href="item.url" target="_blank" rel="noopener" @click.stop>{{ item.title || item.url }}</a>
            <div v-if="item.draft" class="draft">Taslak: {{ item.draft }}</div>
            <div v-if="item.ai" class="ai" :title="[item.ai.reason, item.ai.version].filter(Boolean).join('\n') || undefined">
              <n-tag :type="verdictType[item.ai.verdict]" size="small" :bordered="false">AI: {{ verdictText[item.ai.verdict] }}</n-tag>
              <span v-if="item.ai.verdict !== 'Relevant' && item.ai.reason" class="reason">{{ item.ai.reason }}</span>
            </div>
            <div v-else class="ai"><span class="reason">AI değerlendirmedi</span></div>
            <div v-if="item.sibling" class="sibling" :title="item.sibling.title ?? undefined">
              Benzer bir haber
              <router-link :to="`/cases/${item.sibling.caseId}`" @click.stop>{{ item.sibling.caseName || `Vaka #${item.sibling.caseId}` }}</router-link>
              vakasına bağlandı ({{ item.sibling.reason }}). Aynı olaysa “Sadece bağla” yeterli olabilir.
            </div>
          </td>
          <td>{{ item.sourceName }}</td>
          <td class="nowrap">{{ formatDate(item.publishedAt) }}</td>
          <td class="actions" @click.stop>
            <!-- A real link, so right click / Ctrl-click can open the review in a new tab. -->
            <router-link :to="review(item)" custom v-slot="{ href, navigate }">
              <n-button tag="a" :href="href" type="primary" size="small" @click="navigate">Aç</n-button>
            </router-link>
            <n-button size="small" @click="emit('dismiss', item)">İlgisiz</n-button>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
.table-wrap {
  overflow-x: auto;
}
.inbox-table {
  width: 100%;
  min-width: 720px;
  border-collapse: collapse;
}
.inbox-table th {
  text-align: left;
  font-size: 12px;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: var(--rs-muted);
  font-weight: 600;
  padding: 12px 16px;
  border-bottom: 1px solid var(--rs-border);
}
.inbox-table td {
  padding: 14px 16px;
  border-bottom: 1px solid #eef0f2;
  font-size: 15px;
  vertical-align: middle;
}
.inbox-table tbody tr {
  cursor: pointer;
}
.inbox-table tbody tr:hover,
.inbox-table tbody tr:focus {
  background: #f7f8f9;
}
/* A row reached with Tab shows a clear outline (WCAG 2.4.7); a mouse click does not. */
.inbox-table tbody tr:focus-visible {
  outline: 2px solid var(--rs-accent);
  outline-offset: -2px;
}
.title {
  font-weight: 500;
}
.title a {
  color: var(--rs-ink);
  text-decoration: none;
}
.title a:hover {
  text-decoration: underline;
}
.ai {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 4px 8px;
  margin-top: 4px;
  font-weight: 400;
}
.sibling {
  margin-top: 6px;
  padding: 4px 8px;
  border-left: 3px solid #d4a72c;
  background: #fff8e5;
  font-size: 13px;
  font-weight: 400;
}
.sibling a {
  color: var(--rs-accent);
}
.draft {
  margin-top: 4px;
  font-size: 13px;
  font-weight: 500;
  color: #5c3db0;
}
.reason {
  font-size: 13px;
  color: var(--rs-muted);
}
.nowrap {
  white-space: nowrap;
}
.actions {
  white-space: nowrap;
  text-align: right;
}
.actions > * + * {
  margin-left: 8px;
}
.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
}
</style>
