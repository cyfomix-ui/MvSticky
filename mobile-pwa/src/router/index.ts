import { createRouter, createWebHistory } from 'vue-router'
import LoginView from '../views/LoginView.vue'
import BoardView from '../views/BoardView.vue'
import FlipView from '../views/FlipView.vue'
import NoteDetailView from '../views/NoteDetailView.vue'
import SettingsView from '../views/SettingsView.vue'
import CacheManagementView from '../views/CacheManagementView.vue'
import DriveRecoveryView from '../views/DriveRecoveryView.vue'
import MobileAddView from '../views/MobileAddView.vue'
import LocalSavedListView from '../views/LocalSavedListView.vue'
import ShareTargetView from '../views/ShareTargetView.vue'
import OrganizeView from '../views/OrganizeView.vue'
import LocalNoteEditView from '../views/LocalNoteEditView.vue'
import { loadCachedBoard,loadSessionState,setActiveStorageAccount } from '../services/storage'
import { useAuthStore } from '../stores/auth'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', component: BoardView },
    { path: '/login', component: LoginView },
    { path: '/board', name:'BoardView', component: BoardView },
    { path: '/flip/:id?', component: FlipView, meta:{requiresAuth:true} },
    { path: '/detail/:id', component: NoteDetailView, props: true, meta:{requiresAuth:true} },
    { path: '/settings', component: SettingsView, meta:{requiresAuth:true} },
    { path: '/cache-management', component: CacheManagementView, meta:{requiresAuth:true} },
    { path: '/local-saved', component: LocalSavedListView, meta:{requiresAuth:true} },
    { path: '/share-target', component: ShareTargetView },
    { path: '/drive-recovery', component: DriveRecoveryView, meta:{requiresAuth:true} },
    { path: '/add', component: MobileAddView },
    { path: '/organize', component: OrganizeView, meta:{requiresAuth:true} },
    { path: '/local-edit/:id', component: LocalNoteEditView },
    { path: '/:pathMatch(.*)*', redirect: '/board' }
  ]
})
export default router

let restored=false
router.beforeEach(async(to)=>{
  if(restored||to.path==='/login')return true
  restored=true
  if(to.path!=='/')return true
  const state=await loadSessionState().catch(()=>undefined)
  if(state?.mode==='flip'&&state.selectedNoteId)return `/flip/${encodeURIComponent(state.selectedNoteId)}`
  return '/board'
})

router.beforeEach(async(to)=>{
  if(!to.meta.requiresAuth)return true
  const auth=useAuthStore()
  auth.clearExpired()
  if(auth.authenticated)return true
  if(auth.saved?.accountHash){
    setActiveStorageAccount(auth.saved.accountHash)
    // PWA起動をGoogle認証待ちで止めない。アカウント別キャッシュがあれば即座に画面を表示する。
    // Drive再接続はユーザー操作、または有効なセッショントークンがある場合の画面表示後処理で行う。
    if(await loadCachedBoard(auth.saved.accountHash).catch(()=>null))return true
  }
  auth.returnPath=to.fullPath
  return {path:'/login',query:{returnTo:to.fullPath}}
})
