// Explicit live security checks. Creates one temporary account and deletes only that fixture.
import { randomUUID } from 'node:crypto';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { supabaseConfig } from '../lib/supabase-config.ts';
if (!process.env.APPTA_QA_EMAIL || !process.env.APPTA_QA_PASSWORD || !process.env.npm_execpath) throw new Error('Run npm run test:admin:live with APPTA_QA_EMAIL and APPTA_QA_PASSWORD; the Supabase CLI must be authenticated.');
const repository = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const base=supabaseConfig.url,key=supabaseConfig.publishableKey;
const email='appta-qa-'+randomUUID()+'@example.com';const password='QaOnly!'+randomUUID();let createdId,rootToken,normalToken;
async function call(path,body,token,method='POST'){
 const response=await fetch(base+path,{method,headers:{apikey:key,'Content-Type':'application/json',...(token?{Authorization:'Bearer '+token}:{})},body:JSON.stringify(body)});
 return {status:response.status,body:await response.json().catch(()=>({}))};
}
(async()=>{try{
 const auth=await call('/auth/v1/token?grant_type=password',{email:process.env.APPTA_QA_EMAIL,password:process.env.APPTA_QA_PASSWORD});assert.equal(auth.status,200);rootToken=auth.body.access_token;
 const deny=await call('/functions/v1/appta-user-admin',{action:'list'});assert.equal(deny.status,401);
 const forged=await call('/functions/v1/appta-user-admin',{action:'list'},'invalid-jwt');assert.equal(forged.status,401);
 const list=await call('/functions/v1/appta-user-admin',{action:'list'},rootToken);assert.equal(list.status,200);
 const own=list.body.users.find(u=>u.id===auth.body.user.id);assert.equal(own.role,'admin');assert(own.active);
 const selfDelete=await call('/functions/v1/appta-user-admin',{action:'delete',userId:own.id},rootToken);assert.equal(selfDelete.status,409);
 if(list.body.stats.admins===1){const blockedEdit=await call('/functions/v1/appta-user-admin',{action:'edit',userId:own.id,firstName:'No aplicar',lastName:'Prueba',role:'technician',active:true},rootToken);assert.equal(blockedEdit.status,409);}
 if(list.body.users.filter(u=>u.role==='admin'&&u.active).length===1){const last=await call('/functions/v1/appta-user-admin',{action:'update',userId:own.id,role:'technician',active:true},rootToken);assert.equal(last.status,409);console.log('PASS last active administrator is protected');}
 const create=await call('/functions/v1/appta-user-admin',{action:'create',email,password,role:'technician',firstName:'María José',lastName:'De la Cruz'},rootToken);assert.equal(create.status,201,JSON.stringify(create.body));createdId=create.body.id;
 const normal=await call('/auth/v1/token?grant_type=password',{email,password});assert.equal(normal.status,200);normalToken=normal.body.access_token;
 assert.equal(normal.body.user.app_metadata.operator_profile.first_name,'María José');assert.equal(normal.body.user.app_metadata.operator_profile.last_name,'De la Cruz');
 const directory=await call('/functions/v1/appta-user-admin',{action:'list'},rootToken);const profile=directory.body.users.find(u=>u.id===createdId);assert.equal(profile.firstName,'María José');assert.equal(profile.lastName,'De la Cruz');
 const denied=await call('/functions/v1/appta-user-admin',{action:'list',actorId:own.id},normalToken);assert.equal(denied.status,403);
 const privateMetadata=await call('/auth/v1/user',{app_metadata:{operator_profile:{first_name:'Suplantado',last_name:'Suplantado'}}},normalToken,'PUT');assert.equal(privateMetadata.status,403);
 const metadata=await call('/auth/v1/user',{data:{role:'admin',full_name:'Nombre suplantado'}},normalToken,'PUT');assert.equal(metadata.status,200);
 assert.equal(metadata.body.app_metadata.operator_profile.first_name,'María José');assert.equal(metadata.body.app_metadata.operator_profile.last_name,'De la Cruz');
 const spoof=await call('/functions/v1/appta-user-admin',{action:'list'},normalToken);assert.equal(spoof.status,403);
 const rpc=await call('/rest/v1/rpc/appta_admin_update_role',{p_actor_id:own.id,p_user_id:createdId,p_role:'admin',p_active:true},normalToken);assert.equal(rpc.status,403);
 const editDenied=await call('/functions/v1/appta-user-admin',{action:'edit',userId:createdId,firstName:'No aplicar',lastName:'Prueba',role:'admin',active:true},normalToken);assert.equal(editDenied.status,403);
 const deleteDenied=await call('/functions/v1/appta-user-admin',{action:'delete',userId:own.id},normalToken);assert.equal(deleteDenied.status,403);
 const deleteRpc=await call('/rest/v1/rpc/appta_admin_delete_user',{p_actor_id:own.id,p_user_id:createdId},normalToken);assert.equal(deleteRpc.status,403);
 const edited=await call('/functions/v1/appta-user-admin',{action:'edit',userId:createdId,firstName:'Ana María',lastName:'García',role:'technician',active:true},rootToken);assert.equal(edited.status,200);
 const verifiedProfile=await call('/auth/v1/user',undefined,normalToken,'GET');assert.equal(verifiedProfile.status,200);assert.equal(verifiedProfile.body.app_metadata.operator_profile.first_name,'Ana María');assert.equal(verifiedProfile.body.app_metadata.operator_profile.last_name,'García');
 const promote=await call('/functions/v1/appta-user-admin',{action:'update',userId:createdId,role:'admin',active:true},rootToken);assert.equal(promote.status,200);
 const promoted=await call('/functions/v1/appta-user-admin',{action:'list'},normalToken);assert.equal(promoted.status,200);
 const disable=await call('/functions/v1/appta-user-admin',{action:'update',userId:createdId,role:'technician',active:false},rootToken);assert.equal(disable.status,200);
 const inactive=await call('/functions/v1/appta-user-admin',{action:'list'},normalToken);assert.equal(inactive.status,403);
 const removed=await call('/functions/v1/appta-user-admin',{action:'delete',userId:createdId},rootToken);assert.equal(removed.status,200);
 const missing=await call('/functions/v1/appta-user-admin',{action:'list'},rootToken);assert(!missing.body.users.some(user=>user.id===createdId));
 const rejectedLogin=await call('/auth/v1/token?grant_type=password',{email,password});assert.equal(rejectedLogin.status,400);
 const rejectedUser=await call('/auth/v1/user',undefined,normalToken,'GET');assert.notEqual(rejectedUser.status,200);
 console.log('PASS live edit/delete: names updated in verified identity; self deletion and last-admin demotion blocked; technicians and direct RPC denied; deleted account cannot log in or verify its old session');
 console.log('PASS live API: list/create/update; anonymous denied; technician denied; metadata/actor spoof denied; direct role RPC denied; active roles checked on every request');
}finally{
 if(normalToken)await call('/auth/v1/logout?scope=local',{},normalToken);
 if(rootToken)await call('/auth/v1/logout?scope=local',{},rootToken);
 if(createdId){
  const sql=`delete from auth.users where id = '${createdId}'::uuid and email = '${email}' returning id;`;
  const cleanup=spawnSync(process.execPath,[resolve(dirname(process.env.npm_execpath),'npx-cli.js'),'--yes','supabase','db','query','--linked','--agent','no','--output-format','text',sql],{cwd:repository,encoding:'utf8'});
  if(cleanup.status!==0)throw new Error('Temporary account cleanup failed; review the test fixture in Supabase');
  console.log('Temporary test account deleted. No existing accounts were removed.');
 }
}})().catch(e=>{console.error(e);process.exitCode=1});
