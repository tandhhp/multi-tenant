import type { MeResponse } from './services/api';

export default function access(initialState: { me?: MeResponse | null } | undefined) {
  const me = initialState?.me;
  const isSuperAdmin = Boolean(me?.user?.isSuperAdmin);
  const perms = new Set(me?.permissions ?? []);

  return {
    canViewTenants: isSuperAdmin || perms.has('tenancy.tenant.read'),
    canManageTenants: isSuperAdmin || perms.has('tenancy.tenant.create'),
    canViewMembers: isSuperAdmin || perms.has('identity.member.read'),
    canManageMembers: isSuperAdmin || perms.has('identity.member.manage'),
    canViewRoles: isSuperAdmin || perms.has('identity.role.read'),
    canManageRoles: isSuperAdmin || perms.has('identity.role.manage'),
  };
}
