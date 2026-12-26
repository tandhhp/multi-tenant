import {
  ModalForm,
  PageContainer,
  ProFormSelect,
  ProFormText,
  ProTable,
  type ActionType,
  type ProColumns,
} from '@ant-design/pro-components';
import { PlusOutlined } from '@ant-design/icons';
import { useIntl } from '@umijs/max';
import { App, Button, Drawer, List, Popconfirm, Space, Switch, Tabs, Tag, Typography } from 'antd';
import { useRef, useState } from 'react';
import {
  api,
  type AddTenantDomainRequest,
  type CreateTenantRequest,
  type TenantDomainDto,
  type TenantDto,
  type TenantModuleStateDto,
  type UpdateTenantRequest,
} from '@/services/api';

export default function TenantsPage() {
  const intl = useIntl();
  const { message } = App.useApp();
  const actionRef = useRef<ActionType>(null);

  const [createOpen, setCreateOpen] = useState(false);
  const [editing, setEditing] = useState<TenantDto | null>(null);
  const [drawerTenant, setDrawerTenant] = useState<TenantDto | null>(null);
  const [domains, setDomains] = useState<TenantDomainDto[]>([]);
  const [modules, setModules] = useState<TenantModuleStateDto[]>([]);
  const [drawerLoading, setDrawerLoading] = useState(false);

  const openConfigDrawer = async (tenant: TenantDto) => {
    setDrawerTenant(tenant);
    setDrawerLoading(true);
    try {
      const [d, m] = await Promise.all([
        api.listDomains(tenant.id),
        api.listTenantModules(tenant.id),
      ]);
      setDomains(d);
      setModules(m);
    } catch (err) {
      message.error(err instanceof Error ? err.message : 'Failed to load tenant config');
    } finally {
      setDrawerLoading(false);
    }
  };

  const columns: ProColumns<TenantDto>[] = [
    {
      title: intl.formatMessage({ id: 'tenants.code' }),
      dataIndex: 'code',
      copyable: true,
      width: 160,
    },
    {
      title: intl.formatMessage({ id: 'tenants.name' }),
      dataIndex: 'name',
    },
    {
      title: intl.formatMessage({ id: 'tenants.status' }),
      dataIndex: 'status',
      search: false,
      width: 120,
      render: (_, record) => (
        <Tag color={record.status === 'Active' ? 'green' : 'orange'}>{record.status}</Tag>
      ),
    },
    {
      title: intl.formatMessage({ id: 'tenants.locale' }),
      dataIndex: 'defaultLocale',
      search: false,
      width: 130,
    },
    {
      title: intl.formatMessage({ id: 'tenants.createdAt' }),
      dataIndex: 'createdAtUtc',
      valueType: 'dateTime',
      search: false,
      width: 180,
    },
    {
      title: intl.formatMessage({ id: 'tenants.actions' }),
      valueType: 'option',
      width: 240,
      render: (_, record) => [
        <a key="config" onClick={() => openConfigDrawer(record)}>
          {intl.formatMessage({ id: 'tenants.domains' })} & {intl.formatMessage({ id: 'tenants.modules' })}
        </a>,
        <a key="edit" onClick={() => setEditing(record)}>
          {intl.formatMessage({ id: 'tenants.edit' })}
        </a>,
        <Popconfirm
          key="delete"
          title={intl.formatMessage({ id: 'common.confirmDelete' })}
          onConfirm={async () => {
            await api.deleteTenant(record.id);
            message.success(intl.formatMessage({ id: 'common.success' }));
            actionRef.current?.reload();
          }}
        >
          <a className="text-red-500">{intl.formatMessage({ id: 'common.delete' })}</a>
        </Popconfirm>,
      ],
    },
  ];

  return (
    <PageContainer title={intl.formatMessage({ id: 'tenants.title' })}>
      <ProTable<TenantDto>
        actionRef={actionRef}
        rowKey="id"
        columns={columns}
        search={{ labelWidth: 'auto' }}
        toolBarRender={() => [
          <Button
            key="create"
            type="primary"
            icon={<PlusOutlined />}
            onClick={() => setCreateOpen(true)}
          >
            {intl.formatMessage({ id: 'tenants.create' })}
          </Button>,
        ]}
        request={async (params) => {
          const res = await api.listTenants({
            page: params.current,
            pageSize: params.pageSize,
            search: (params.name as string) || (params.code as string) || undefined,
          });
          return {
            data: res.items,
            total: res.totalCount,
            success: true,
          };
        }}
      />

      <ModalForm<CreateTenantRequest>
        title={intl.formatMessage({ id: 'tenants.create' })}
        open={createOpen}
        onOpenChange={setCreateOpen}
        modalProps={{ destroyOnHidden: true }}
        onFinish={async (values) => {
          try {
            await api.createTenant(values);
            message.success(intl.formatMessage({ id: 'common.success' }));
            actionRef.current?.reload();
            return true;
          } catch (err) {
            message.error(err instanceof Error ? err.message : 'Error');
            return false;
          }
        }}
      >
        <ProFormText
          name="code"
          label={intl.formatMessage({ id: 'tenants.code' })}
          rules={[{ required: true }, { pattern: /^[a-z0-9-]+$/ }]}
        />
        <ProFormText
          name="name"
          label={intl.formatMessage({ id: 'tenants.name' })}
          rules={[{ required: true }]}
        />
        <ProFormSelect
          name="defaultLocale"
          label={intl.formatMessage({ id: 'tenants.locale' })}
          initialValue="vi-VN"
          options={[
            { label: 'Tiếng Việt (vi-VN)', value: 'vi-VN' },
            { label: 'English (en-US)', value: 'en-US' },
          ]}
          rules={[{ required: true }]}
        />
        <ProFormText
          name="primaryDomain"
          label={intl.formatMessage({ id: 'tenants.primaryDomain' })}
          placeholder="site1.localhost"
        />
      </ModalForm>

      <ModalForm<Omit<UpdateTenantRequest, 'rowVersion'>>
        title={intl.formatMessage({ id: 'tenants.edit' })}
        open={Boolean(editing)}
        onOpenChange={(open) => !open && setEditing(null)}
        modalProps={{ destroyOnHidden: true }}
        initialValues={
          editing
            ? {
                name: editing.name,
                status: editing.status === 'Active' ? 1 : editing.status === 'Suspended' ? 2 : 3,
                defaultLocale: editing.defaultLocale,
              }
            : undefined
        }
        onFinish={async (values) => {
          if (!editing) return false;
          try {
            await api.updateTenant(editing.id, {
              ...values,
              rowVersion: editing.rowVersion,
            });
            message.success(intl.formatMessage({ id: 'common.success' }));
            setEditing(null);
            actionRef.current?.reload();
            return true;
          } catch (err) {
            message.error(err instanceof Error ? err.message : 'Error');
            return false;
          }
        }}
      >
        <ProFormText
          name="name"
          label={intl.formatMessage({ id: 'tenants.name' })}
          rules={[{ required: true }]}
        />
        <ProFormSelect
          name="status"
          label={intl.formatMessage({ id: 'tenants.status' })}
          options={[
            { label: 'Active', value: 1 },
            { label: 'Suspended', value: 2 },
            { label: 'Archived', value: 3 },
          ]}
          rules={[{ required: true }]}
        />
        <ProFormSelect
          name="defaultLocale"
          label={intl.formatMessage({ id: 'tenants.locale' })}
          options={[
            { label: 'Tiếng Việt (vi-VN)', value: 'vi-VN' },
            { label: 'English (en-US)', value: 'en-US' },
          ]}
          rules={[{ required: true }]}
        />
      </ModalForm>

      <Drawer
        title={drawerTenant ? `${drawerTenant.name} (${drawerTenant.code})` : ''}
        width={640}
        open={Boolean(drawerTenant)}
        onClose={() => setDrawerTenant(null)}
        loading={drawerLoading}
      >
        <Tabs
          items={[
            {
              key: 'modules',
              label: intl.formatMessage({ id: 'tenants.modules' }),
              children: (
                <List
                  dataSource={modules}
                  renderItem={(mod) => (
                    <List.Item
                      actions={[
                        <Switch
                          key="toggle"
                          checked={mod.isEnabled}
                          disabled={mod.isCore}
                          onChange={async (checked) => {
                            if (!drawerTenant) return;
                            try {
                              const updated = await api.toggleTenantModule(drawerTenant.id, mod.moduleCode, {
                                isEnabled: checked,
                              });
                              setModules((prev) =>
                                prev.map((m) => (m.moduleCode === updated.moduleCode ? updated : m)),
                              );
                              message.success(intl.formatMessage({ id: 'common.success' }));
                            } catch (err) {
                              message.error(err instanceof Error ? err.message : 'Toggle failed');
                            }
                          }}
                        />,
                      ]}
                    >
                      <List.Item.Meta
                        title={
                          <Space>
                            <span>{mod.name}</span>
                            <Tag>{mod.category}</Tag>
                            {mod.isCore && <Tag color="blue">Core</Tag>}
                          </Space>
                        }
                        description={
                          mod.dependsOn.length > 0 ? (
                            <Typography.Text type="secondary">
                              Depends on: {mod.dependsOn.join(', ')}
                            </Typography.Text>
                          ) : (
                            mod.moduleCode
                          )
                        }
                      />
                    </List.Item>
                  )}
                />
              ),
            },
            {
              key: 'domains',
              label: intl.formatMessage({ id: 'tenants.domains' }),
              children: (
                <div className="flex flex-col gap-4">
                  <ModalForm<AddTenantDomainRequest>
                    title={intl.formatMessage({ id: 'tenants.domains' })}
                    trigger={
                      <Button type="primary" icon={<PlusOutlined />} className="self-start">
                        Add Domain
                      </Button>
                    }
                    modalProps={{ destroyOnHidden: true }}
                    onFinish={async (values) => {
                      if (!drawerTenant) return false;
                      try {
                        const created = await api.addDomain(drawerTenant.id, values);
                        setDomains((prev) => [...prev, created]);
                        message.success(intl.formatMessage({ id: 'common.success' }));
                        return true;
                      } catch (err) {
                        message.error(err instanceof Error ? err.message : 'Error');
                        return false;
                      }
                    }}
                  >
                    <ProFormText name="domain" label="Domain" rules={[{ required: true }]} />
                  </ModalForm>

                  <List
                    dataSource={domains}
                    renderItem={(dom) => (
                      <List.Item
                        actions={[
                          <Popconfirm
                            key="del"
                            title={intl.formatMessage({ id: 'common.confirmDelete' })}
                            onConfirm={async () => {
                              if (!drawerTenant) return;
                              await api.removeDomain(drawerTenant.id, dom.id);
                              setDomains((prev) => prev.filter((d) => d.id !== dom.id));
                              message.success(intl.formatMessage({ id: 'common.success' }));
                            }}
                          >
                            <a className="text-red-500">{intl.formatMessage({ id: 'common.delete' })}</a>
                          </Popconfirm>,
                        ]}
                      >
                        <List.Item.Meta
                          title={
                            <Space>
                              <span>{dom.domain}</span>
                              {dom.isPrimary && <Tag color="green">Primary</Tag>}
                            </Space>
                          }
                        />
                      </List.Item>
                    )}
                  />
                </div>
              ),
            },
          ]}
        />
      </Drawer>
    </PageContainer>
  );
}
