import { defineConfig } from '@umijs/max';

export default defineConfig({
  esbuildMinifyIIFE: true,
  antd: {},
  access: {},
  model: {},
  initialState: {},
  request: {},
  layout: {
    title: 'MultiTenant Platform',
  },
  locale: {
    default: 'vi-VN',
    antd: true,
    baseNavigator: false,
  },
  proxy: {
    '/api': {
      target: 'http://localhost:5000',
      changeOrigin: true,
    },
  },
  routes: [
    {
      path: '/login',
      component: './Login',
      layout: false,
    },
    {
      path: '/',
      redirect: '/platform/tenants',
    },
    {
      name: 'menu.tenants',
      path: '/platform/tenants',
      icon: 'GlobalOutlined',
      component: './Tenants',
      access: 'canViewTenants',
    },
    {
      name: 'menu.members',
      path: '/identity/members',
      icon: 'TeamOutlined',
      component: './Members',
      access: 'canViewMembers',
    },
    {
      name: 'menu.roles',
      path: '/identity/roles',
      icon: 'SafetyCertificateOutlined',
      component: './Roles',
      access: 'canViewRoles',
    },
  ],
  npmClient: 'npm',
});
