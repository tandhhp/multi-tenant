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
import { App, Button, Popconfirm, Space, Tag } from 'antd';
import { useEffect, useRef, useState } from 'react';
import {
  api,
  type AddMemberRequest,
  type MemberDto,
  type RoleDto,
  type UpdateMemberRequest,
} from '@/services/api';

export default function MembersPage() {
  const intl = useIntl();
  const { message } = App.useApp();
  const actionRef = useRef<ActionType>(null);
  const [roles, setRoles] = useState<RoleDto[]>([]);
  const [addOpen, setAddOpen] = useState(false);
  const [editing, setEditing] = useState<MemberDto | null>(null);

  useEffect(() => {
    api.listRoles().then(setRoles).catch(() => {});
  }, []);

  const roleOptions = roles.map((r) => ({ label: `${r.name} (${r.code})`, value: r.id }));

  const columns: ProColumns<MemberDto>[] = [
    {
      title: intl.formatMessage({ id: 'members.email' }),
      dataIndex: 'email',
      copyable: true,
    },
    {
      title: intl.formatMessage({ id: 'members.fullName' }),
      dataIndex: 'fullName',
    },
    {
      title: intl.formatMessage({ id: 'members.roles' }),
      dataIndex: 'roles',
      search: false,
      render: (_, record) => (
        <Space wrap>
          {record.roles.map((r) => (
            <Tag key={r.id} color="blue">
              {r.name}
            </Tag>
          ))}
        </Space>
      ),
    },
    {
      title: intl.formatMessage({ id: 'members.status' }),
      dataIndex: 'status',
      search: false,
      width: 120,
      render: (_, record) => (
        <Tag color={record.status === 'Active' ? 'green' : 'orange'}>{record.status}</Tag>
      ),
    },
    {
      title: intl.formatMessage({ id: 'tenants.actions' }),
      valueType: 'option',
      width: 180,
      render: (_, record) => [
        <a key="edit" onClick={() => setEditing(record)}>
          {intl.formatMessage({ id: 'members.edit' })}
        </a>,
        <Popconfirm
          key="delete"
          title={intl.formatMessage({ id: 'common.confirmDelete' })}
          onConfirm={async () => {
            await api.removeMember(record.membershipId);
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
    <PageContainer title={intl.formatMessage({ id: 'members.title' })}>
      <ProTable<MemberDto>
        actionRef={actionRef}
        rowKey="membershipId"
        columns={columns}
        toolBarRender={() => [
          <Button key="add" type="primary" icon={<PlusOutlined />} onClick={() => setAddOpen(true)}>
            {intl.formatMessage({ id: 'members.add' })}
          </Button>,
        ]}
        request={async (params) => {
          const res = await api.listMembers({
            page: params.current,
            pageSize: params.pageSize,
            search: (params.email as string) || (params.fullName as string) || undefined,
          });
          return { data: res.items, total: res.totalCount, success: true };
        }}
      />

      <ModalForm<AddMemberRequest>
        title={intl.formatMessage({ id: 'members.add' })}
        open={addOpen}
        onOpenChange={setAddOpen}
        modalProps={{ destroyOnHidden: true }}
        onFinish={async (values) => {
          try {
            await api.addMember(values);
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
          name="email"
          label={intl.formatMessage({ id: 'members.email' })}
          rules={[{ required: true }, { type: 'email' }]}
        />
        <ProFormText
          name="fullName"
          label={intl.formatMessage({ id: 'members.fullName' })}
          rules={[{ required: true }]}
        />
        <ProFormText.Password name="initialPassword" label="Initial Password (optional)" />
        <ProFormSelect
          name="roleIds"
          label={intl.formatMessage({ id: 'members.roles' })}
          mode="multiple"
          options={roleOptions}
          rules={[{ required: true }]}
        />
      </ModalForm>

      <ModalForm<Omit<UpdateMemberRequest, 'rowVersion'>>
        title={intl.formatMessage({ id: 'members.edit' })}
        open={Boolean(editing)}
        onOpenChange={(open) => !open && setEditing(null)}
        modalProps={{ destroyOnHidden: true }}
        initialValues={
          editing
            ? {
                status: editing.status === 'Active' ? 1 : editing.status === 'Invited' ? 2 : 3,
                roleIds: editing.roles.map((r) => r.id),
              }
            : undefined
        }
        onFinish={async (values) => {
          if (!editing) return false;
          try {
            await api.updateMember(editing.membershipId, {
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
        <ProFormSelect
          name="status"
          label={intl.formatMessage({ id: 'members.status' })}
          options={[
            { label: 'Active', value: 1 },
            { label: 'Invited', value: 2 },
            { label: 'Suspended', value: 3 },
          ]}
          rules={[{ required: true }]}
        />
        <ProFormSelect
          name="roleIds"
          label={intl.formatMessage({ id: 'members.roles' })}
          mode="multiple"
          options={roleOptions}
          rules={[{ required: true }]}
        />
      </ModalForm>
    </PageContainer>
  );
}
