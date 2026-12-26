import {
  ModalForm,
  PageContainer,
  ProFormCheckbox,
  ProFormText,
  ProTable,
  type ActionType,
  type ProColumns,
} from '@ant-design/pro-components';
import { PlusOutlined } from '@ant-design/icons';
import { useIntl } from '@umijs/max';
import { App, Button, Popconfirm, Space, Tag } from 'antd';
import { useEffect, useRef, useState } from 'react';
import {
  api,
  type CreateRoleRequest,
  type PermissionCatalogDto,
  type RoleDto,
  type UpdateRoleRequest,
} from '@/services/api';

export default function RolesPage() {
  const intl = useIntl();
  const { message } = App.useApp();
  const actionRef = useRef<ActionType>(null);
  const [permissions, setPermissions] = useState<PermissionCatalogDto[]>([]);
  const [createOpen, setCreateOpen] = useState(false);
  const [editing, setEditing] = useState<RoleDto | null>(null);

  useEffect(() => {
    api.listPermissions().then(setPermissions).catch(() => {});
  }, []);

  const permOptions = permissions.map((p) => ({
    label: `${p.code} — ${p.description}`,
    value: p.code,
  }));

  const columns: ProColumns<RoleDto>[] = [
    {
      title: intl.formatMessage({ id: 'roles.code' }),
      dataIndex: 'code',
      width: 180,
    },
    {
      title: intl.formatMessage({ id: 'roles.name' }),
      dataIndex: 'name',
      width: 200,
    },
    {
      title: intl.formatMessage({ id: 'roles.permissions' }),
      dataIndex: 'permissions',
      search: false,
      render: (_, record) => (
        <Space wrap>
          {record.permissions.map((p) => (
            <Tag key={p}>{p}</Tag>
          ))}
        </Space>
      ),
    },
    {
      title: intl.formatMessage({ id: 'tenants.actions' }),
      valueType: 'option',
      width: 160,
      render: (_, record) =>
        record.isSystem
          ? [<Tag key="sys" color="blue">System</Tag>]
          : [
              <a key="edit" onClick={() => setEditing(record)}>
                {intl.formatMessage({ id: 'roles.edit' })}
              </a>,
              <Popconfirm
                key="del"
                title={intl.formatMessage({ id: 'common.confirmDelete' })}
                onConfirm={async () => {
                  await api.deleteRole(record.id);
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
    <PageContainer title={intl.formatMessage({ id: 'roles.title' })}>
      <ProTable<RoleDto>
        actionRef={actionRef}
        rowKey="id"
        search={false}
        columns={columns}
        toolBarRender={() => [
          <Button key="create" type="primary" icon={<PlusOutlined />} onClick={() => setCreateOpen(true)}>
            {intl.formatMessage({ id: 'roles.create' })}
          </Button>,
        ]}
        request={async () => {
          const data = await api.listRoles();
          return { data, total: data.length, success: true };
        }}
      />

      <ModalForm<CreateRoleRequest>
        title={intl.formatMessage({ id: 'roles.create' })}
        open={createOpen}
        onOpenChange={setCreateOpen}
        modalProps={{ destroyOnHidden: true }}
        onFinish={async (values) => {
          try {
            await api.createRole(values);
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
          label={intl.formatMessage({ id: 'roles.code' })}
          rules={[{ required: true }, { pattern: /^[a-z0-9-_]+$/ }]}
        />
        <ProFormText
          name="name"
          label={intl.formatMessage({ id: 'roles.name' })}
          rules={[{ required: true }]}
        />
        <ProFormCheckbox.Group
          name="permissions"
          label={intl.formatMessage({ id: 'roles.permissions' })}
          options={permOptions}
          rules={[{ required: true }]}
        />
      </ModalForm>

      <ModalForm<Omit<UpdateRoleRequest, 'rowVersion'>>
        title={intl.formatMessage({ id: 'roles.edit' })}
        open={Boolean(editing)}
        onOpenChange={(open) => !open && setEditing(null)}
        modalProps={{ destroyOnHidden: true }}
        initialValues={editing ? { name: editing.name, permissions: editing.permissions } : undefined}
        onFinish={async (values) => {
          if (!editing) return false;
          try {
            await api.updateRole(editing.id, { ...values, rowVersion: editing.rowVersion });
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
          label={intl.formatMessage({ id: 'roles.name' })}
          rules={[{ required: true }]}
        />
        <ProFormCheckbox.Group
          name="permissions"
          label={intl.formatMessage({ id: 'roles.permissions' })}
          options={permOptions}
          rules={[{ required: true }]}
        />
      </ModalForm>
    </PageContainer>
  );
}
