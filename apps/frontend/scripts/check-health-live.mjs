// Read the real technical singleton and verify that it grants no anonymous writes.
import assert from 'node:assert/strict';
import { supabaseConfig } from '../lib/supabase-config.ts';
const url = `${supabaseConfig.url}/rest/v1/appta_service_health`;
const headers = { apikey: supabaseConfig.publishableKey };
const response = await fetch(`${url}?id=eq.1&select=marker&limit=1`, { headers, cache: 'no-store', signal: AbortSignal.timeout(15000) });
assert.equal(response.status, 200);
assert.deepEqual(await response.json(), [{ marker: 'appta-db-ready' }]);
const denied = await fetch(url, { method: 'POST', headers: { ...headers, 'Content-Type': 'application/json' }, body: JSON.stringify({ id: 1, marker: 'appta-db-ready' }), signal: AbortSignal.timeout(15000) });
assert([401, 403].includes(denied.status), 'The technical table must not accept anonymous writes');
const roles = await fetch(`${supabaseConfig.url}/rest/v1/appta_user_roles?select=user_id&limit=1`, { headers, signal: AbortSignal.timeout(15000) });
assert([200, 401, 403].includes(roles.status));
if (roles.status === 200) assert.deepEqual(await roles.json(), [], 'The health check must not expose private role records');
console.log('PASS: Real database health check succeeded; anonymous writes denied and private operator roles remain protected.');
