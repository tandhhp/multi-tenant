import type { components } from './api.schema';

export type Schemas = components['schemas'];
export type LoginRequest = Schemas['LoginRequest'];
export type LoginResponse = Schemas['LoginResponse'];
export type MeResponse = Schemas['MeResponse'];
export type TenantDto = Schemas['TenantDto'];
export type CreateTenantRequest = Schemas['CreateTenantRequest'];
export type UpdateTenantRequest = Schemas['UpdateTenantRequest'];
export type TenantDomainDto = Schemas['TenantDomainDto'];
export type AddTenantDomainRequest = Schemas['AddTenantDomainRequest'];
export type TenantModuleStateDto = Schemas['TenantModuleStateDto'];
export type ToggleTenantModuleRequest = Schemas['ToggleTenantModuleRequest'];
export type MemberDto = Schemas['MemberDto'];
export type AddMemberRequest = Schemas['AddMemberRequest'];
export type UpdateMemberRequest = Schemas['UpdateMemberRequest'];
export type RoleDto = Schemas['RoleDto'];
export type CreateRoleRequest = Schemas['CreateRoleRequest'];
export type UpdateRoleRequest = Schemas['UpdateRoleRequest'];
export type PermissionCatalogDto = Schemas['PermissionCatalogDto'];
export type PagedResult<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

const ACCESS_TOKEN_KEY = 'mt_access_token';
const REFRESH_TOKEN_KEY = 'mt_refresh_token';
const TENANT_ID_KEY = 'mt_tenant_id';

export const authStorage = {
  getAccessToken: () => localStorage.getItem(ACCESS_TOKEN_KEY),
  getRefreshToken: () => localStorage.getItem(REFRESH_TOKEN_KEY),
  getTenantId: () => localStorage.getItem(TENANT_ID_KEY),
  setTokens: (accessToken: string, refreshToken: string) => {
    localStorage.setItem(ACCESS_TOKEN_KEY, accessToken);
    localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
  },
  setTenantId: (tenantId: string | null) => {
    if (tenantId) localStorage.setItem(TENANT_ID_KEY, tenantId);
    else localStorage.removeItem(TENANT_ID_KEY);
  },
  clear: () => {
    localStorage.removeItem(ACCESS_TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
    localStorage.removeItem(TENANT_ID_KEY);
  },
};

export class ApiProblemError extends Error {
  status: number;
  code?: string;
  errors?: Record<string, string[]>;

  constructor(status: number, message: string, code?: string, errors?: Record<string, string[]>) {
    super(message);
    this.status = status;
    this.code = code;
    this.errors = errors;
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body) {
    headers.set('Content-Type', 'application/json');
  }

  const token = authStorage.getAccessToken();
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const tenantId = authStorage.getTenantId();
  if (tenantId) {
    headers.set('X-Tenant-Id', tenantId);
  }

  const res = await fetch(path, { ...init, headers });
  if (res.status === 204) {
    return undefined as T;
  }

  const text = await res.text();
  const data = text ? JSON.parse(text) : null;

  if (!res.ok) {
    const detail = data?.detail || data?.title || `HTTP ${res.status}`;
    throw new ApiProblemError(res.status, detail, data?.code, data?.errors);
  }

  return data as T;
}

export const api = {
  login: (body: LoginRequest) =>
    request<LoginResponse>('/api/v1/auth/login', { method: 'POST', body: JSON.stringify(body) }),
  logout: (refreshToken: string) =>
    request<void>('/api/v1/auth/logout', { method: 'POST', body: JSON.stringify({ refreshToken }) }),
  me: () => request<MeResponse>('/api/v1/auth/me'),

  listTenants: (params: { page?: number; pageSize?: number; search?: string; sort?: string }) => {
    const qs = new URLSearchParams();
    if (params.page) qs.set('page', String(params.page));
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.search) qs.set('search', params.search);
    if (params.sort) qs.set('sort', params.sort);
    return request<PagedResult<TenantDto>>(`/api/v1/tenants?${qs.toString()}`);
  },
  createTenant: (body: CreateTenantRequest) =>
    request<TenantDto>('/api/v1/tenants', { method: 'POST', body: JSON.stringify(body) }),
  updateTenant: (id: string, body: UpdateTenantRequest) =>
    request<TenantDto>(`/api/v1/tenants/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteTenant: (id: string) =>
    request<void>(`/api/v1/tenants/${id}`, { method: 'DELETE' }),

  listDomains: (tenantId: string) =>
    request<TenantDomainDto[]>(`/api/v1/tenants/${tenantId}/domains`),
  addDomain: (tenantId: string, body: AddTenantDomainRequest) =>
    request<TenantDomainDto>(`/api/v1/tenants/${tenantId}/domains`, { method: 'POST', body: JSON.stringify(body) }),
  removeDomain: (tenantId: string, domainId: string) =>
    request<void>(`/api/v1/tenants/${tenantId}/domains/${domainId}`, { method: 'DELETE' }),

  listTenantModules: (tenantId: string) =>
    request<TenantModuleStateDto[]>(`/api/v1/tenants/${tenantId}/modules`),
  toggleTenantModule: (tenantId: string, moduleCode: string, body: ToggleTenantModuleRequest) =>
    request<TenantModuleStateDto>(`/api/v1/tenants/${tenantId}/modules/${moduleCode}`, {
      method: 'PUT',
      body: JSON.stringify(body),
    }),

  listMembers: (params: { page?: number; pageSize?: number; search?: string }) => {
    const qs = new URLSearchParams();
    if (params.page) qs.set('page', String(params.page));
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.search) qs.set('search', params.search);
    return request<PagedResult<MemberDto>>(`/api/v1/identity/members?${qs.toString()}`);
  },
  addMember: (body: AddMemberRequest) =>
    request<MemberDto>('/api/v1/identity/members', { method: 'POST', body: JSON.stringify(body) }),
  updateMember: (membershipId: string, body: UpdateMemberRequest) =>
    request<MemberDto>(`/api/v1/identity/members/${membershipId}`, { method: 'PUT', body: JSON.stringify(body) }),
  removeMember: (membershipId: string) =>
    request<void>(`/api/v1/identity/members/${membershipId}`, { method: 'DELETE' }),

  listRoles: () => request<RoleDto[]>('/api/v1/identity/roles'),
  createRole: (body: CreateRoleRequest) =>
    request<RoleDto>('/api/v1/identity/roles', { method: 'POST', body: JSON.stringify(body) }),
  updateRole: (roleId: string, body: UpdateRoleRequest) =>
    request<RoleDto>(`/api/v1/identity/roles/${roleId}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteRole: (roleId: string) =>
    request<void>(`/api/v1/identity/roles/${roleId}`, { method: 'DELETE' }),
  listPermissions: () => request<PermissionCatalogDto[]>('/api/v1/identity/permissions'),
};
