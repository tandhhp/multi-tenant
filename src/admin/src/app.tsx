import type { RunTimeLayoutConfig } from '@umijs/max';
import { history, SelectLang, useIntl } from '@umijs/max';
import { Button, Select, Space, Typography } from 'antd';
import { LogoutOutlined } from '@ant-design/icons';
import { api, authStorage, type MeResponse } from './services/api';

export interface InitialState {
  me: MeResponse | null;
}

export async function getInitialState(): Promise<InitialState> {
  const token = authStorage.getAccessToken();
  if (!token) {
    if (history.location.pathname !== '/login') {
      history.push('/login');
    }
    return { me: null };
  }

  try {
    const me = await api.me();
    if (!authStorage.getTenantId() && me.tenants && me.tenants.length > 0) {
      authStorage.setTenantId(me.tenants[0].tenantId);
    }
    return { me };
  } catch {
    authStorage.clear();
    if (history.location.pathname !== '/login') {
      history.push('/login');
    }
    return { me: null };
  }
}

export const layout: RunTimeLayoutConfig = ({ initialState, setInitialState }) => {
  return {
    layout: 'mix',
    actionsRender: () => {
      const tenants = initialState?.me?.tenants ?? [];
      const currentTenantId = authStorage.getTenantId() ?? undefined;

      return [
        <TenantSwitcher
          key="tenant"
          tenants={tenants}
          value={currentTenantId}
          onChange={async (tenantId) => {
            authStorage.setTenantId(tenantId);
            const me = await api.me();
            await setInitialState({ me });
            window.location.reload();
          }}
        />,
        <SelectLang key="lang" />,
        <LogoutButton
          key="logout"
          onLogout={async () => {
            const refresh = authStorage.getRefreshToken();
            if (refresh) {
              try {
                await api.logout(refresh);
              } catch {
                // ignore
              }
            }
            authStorage.clear();
            await setInitialState({ me: null });
            history.push('/login');
          }}
        />,
      ];
    },
  };
};

function TenantSwitcher({
  tenants,
  value,
  onChange,
}: {
  tenants: NonNullable<MeResponse['tenants']>;
  value?: string;
  onChange: (tenantId: string) => void;
}) {
  const intl = useIntl();
  return (
    <Space size="small" className="mr-2">
      <Typography.Text type="secondary" className="hidden md:inline">
        {intl.formatMessage({ id: 'app.selectTenant' })}:
      </Typography.Text>
      <Select
        size="small"
        style={{ minWidth: 180 }}
        value={value}
        onChange={onChange}
        options={tenants.map((t) => ({
          label: `${t.name} (${t.code})`,
          value: t.tenantId,
        }))}
      />
    </Space>
  );
}

function LogoutButton({ onLogout }: { onLogout: () => void }) {
  const intl = useIntl();
  return (
    <Button
      type="text"
      size="small"
      icon={<LogoutOutlined />}
      onClick={onLogout}
    >
      {intl.formatMessage({ id: 'app.logout' })}
    </Button>
  );
}
