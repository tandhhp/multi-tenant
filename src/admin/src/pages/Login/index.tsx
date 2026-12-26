import { LockOutlined, UserOutlined } from '@ant-design/icons';
import { LoginForm, ProFormText } from '@ant-design/pro-components';
import { history, SelectLang, useIntl, useModel } from '@umijs/max';
import { App, theme } from 'antd';
import { api, authStorage, type LoginRequest } from '@/services/api';

export default function LoginPage() {
  const intl = useIntl();
  const { message } = App.useApp();
  const { token } = theme.useToken();
  const { refresh } = useModel('@@initialState');

  const handleSubmit = async (values: LoginRequest) => {
    try {
      const res = await api.login(values);
      authStorage.setTokens(res.accessToken, res.refreshToken);
      if (res.tenants.length > 0) {
        authStorage.setTenantId(res.tenants[0].tenantId);
      }
      await refresh();
      message.success(intl.formatMessage({ id: 'common.success' }));
      history.push('/platform/tenants');
    } catch (err) {
      message.error(err instanceof Error ? err.message : 'Login failed');
    }
  };

  return (
    <div
      className="min-h-screen flex flex-col justify-center items-center p-6"
      style={{ backgroundColor: token.colorBgLayout }}
    >
      <div className="absolute top-4 right-6">
        <SelectLang />
      </div>
      <div
        className="w-full max-w-md rounded-xl p-6 shadow-sm"
        style={{ backgroundColor: token.colorBgContainer, border: `1px solid ${token.colorBorderSecondary}` }}
      >
        <LoginForm<LoginRequest>
          title={intl.formatMessage({ id: 'login.title' })}
          subTitle={intl.formatMessage({ id: 'login.subtitle' })}
          submitter={{
            searchConfig: { submitText: intl.formatMessage({ id: 'login.submit' }) },
          }}
          onFinish={handleSubmit}
        >
          <ProFormText
            name="email"
            fieldProps={{ size: 'large', prefix: <UserOutlined /> }}
            placeholder={intl.formatMessage({ id: 'login.email' })}
            rules={[
              { required: true, message: 'Email is required' },
              { type: 'email', message: 'Invalid email' },
            ]}
          />
          <ProFormText.Password
            name="password"
            fieldProps={{ size: 'large', prefix: <LockOutlined /> }}
            placeholder={intl.formatMessage({ id: 'login.password' })}
            rules={[{ required: true, message: 'Password is required' }]}
          />
        </LoginForm>
      </div>
    </div>
  );
}
