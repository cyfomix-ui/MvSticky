import {describe,it,expect} from 'vitest'
import {createDriveError,AppError} from '../src/services/errors'
function res(status:number,reason?:string){return new Response(JSON.stringify({error:{message:'m',errors:reason?[{reason,message:'d'}]:[]}}),{status,headers:{'Content-Type':'application/json'}})}
describe('Drive errors',()=>{
it('401',async()=>expect((await createDriveError(res(401))).code).toBe('TOKEN_EXPIRED'))
it('403 scope',async()=>expect((await createDriveError(res(403,'insufficientPermissions'))).code).toBe('SCOPE_INSUFFICIENT'))
it('403 auth scope',async()=>expect((await createDriveError(res(403,'insufficientAuthenticationScopes'))).code).toBe('SCOPE_INSUFFICIENT'))
it('403 disabled',async()=>expect((await createDriveError(res(403,'accessNotConfigured'))).code).toBe('DRIVE_API_DISABLED'))
it('403 rate',async()=>expect((await createDriveError(res(403,'rateLimitExceeded'))).code).toBe('RATE_LIMITED'))
it('unknown 403',async()=>expect((await createDriveError(res(403,'other'))).status).toBe(403))
it('404',async()=>expect((await createDriveError(res(404))).code).toBe('FILE_NOT_FOUND'))
it('429',async()=>expect((await createDriveError(res(429))).code).toBe('RATE_LIMITED'))
it('500',async()=>expect((await createDriveError(res(500))).code).toBe('SERVER_ERROR'))
it('non json',async()=>expect(await createDriveError(new Response('bad',{status:500}))).toBeInstanceOf(AppError))
})
