import { afterEach, beforeAll, vi } from 'vitest'
beforeAll(()=>{
  Object.defineProperty(URL, 'createObjectURL', { configurable: true, value: vi.fn(()=>'blob:test') })
  Object.defineProperty(URL, 'revokeObjectURL', { configurable: true, value: vi.fn() })
})
afterEach(()=>{ vi.clearAllMocks(); localStorage.clear(); sessionStorage.clear() })
