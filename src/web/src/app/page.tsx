import { headers } from 'next/headers';

interface PublicSiteContext {
  tenantId: string;
  code: string;
  name: string;
  defaultLocale: string;
  status: string;
  enabledModules: string[];
}

async function fetchSiteContext(host: string): Promise<{ site: PublicSiteContext | null; error?: string }> {
  const apiBase = process.env.API_BASE_URL || 'http://localhost:5000';
  try {
    const res = await fetch(
      `${apiBase}/api/v1/public/site-context?host=${encodeURIComponent(host)}`,
      { cache: 'no-store' },
    );

    if (res.status === 404) {
      return { site: null };
    }

    if (!res.ok) {
      return { site: null, error: `API returned HTTP ${res.status}` };
    }

    return { site: (await res.json()) as PublicSiteContext };
  } catch (err) {
    return { site: null, error: err instanceof Error ? err.message : 'Unable to reach API' };
  }
}

export default async function HomePage() {
  const hdrs = await headers();
  const hostHeader = hdrs.get('x-forwarded-host') || hdrs.get('host') || 'localhost';
  const host = hostHeader.split(':')[0];
  const { site, error } = await fetchSiteContext(host);

  if (error) {
    return (
      <main className="mx-auto max-w-3xl px-6 py-20">
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-8">
          <h1 className="text-2xl font-semibold text-amber-900">Không thể kết nối máy chủ API</h1>
          <p className="mt-2 text-sm text-amber-800">{error}</p>
        </div>
      </main>
    );
  }

  if (!site) {
    return (
      <main className="mx-auto max-w-3xl px-6 py-20">
        <div className="rounded-2xl border border-slate-200 bg-white p-8 shadow-sm">
          <h1 className="text-2xl font-semibold text-slate-900">Website chưa được cấu hình</h1>
          <p className="mt-2 text-sm text-slate-600">
            Tên miền <code className="rounded bg-slate-100 px-1.5 py-0.5">{host}</code> chưa được gắn với
            website nào trên nền tảng.
          </p>
        </div>
      </main>
    );
  }

  if (site.status !== 'Active') {
    return (
      <main className="mx-auto max-w-3xl px-6 py-20">
        <div className="rounded-2xl border border-red-200 bg-red-50 p-8">
          <h1 className="text-2xl font-semibold text-red-900">{site.name}</h1>
          <p className="mt-2 text-sm text-red-800">Website hiện đang ở trạng thái: {site.status}</p>
        </div>
      </main>
    );
  }

  return (
    <main className="mx-auto max-w-5xl px-6 py-16">
      <header className="rounded-2xl border border-slate-200 bg-white p-8 shadow-sm">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-indigo-600">
              Multi-Tenant Public Portal
            </p>
            <h1 className="mt-1 text-3xl font-bold text-slate-900">{site.name}</h1>
            <p className="mt-1 text-sm text-slate-500">
              Domain: <span className="font-medium text-slate-700">{host}</span> · Code:{' '}
              <span className="font-medium text-slate-700">{site.code}</span> · Locale:{' '}
              <span className="font-medium text-slate-700">{site.defaultLocale}</span>
            </p>
          </div>
          <span className="rounded-full bg-emerald-50 px-3 py-1 text-xs font-medium text-emerald-700 ring-1 ring-emerald-200">
            {site.status}
          </span>
        </div>
      </header>

      <section className="mt-8">
        <h2 className="text-lg font-semibold text-slate-900">Phân hệ đang kích hoạt</h2>
        <div className="mt-4 grid grid-cols-1 gap-4 sm:grid-cols-2 md:grid-cols-3">
          {site.enabledModules.map((mod) => (
            <div
              key={mod}
              className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs"
            >
              <div className="text-sm font-semibold text-slate-900">{mod}</div>
              <div className="mt-1 text-xs text-emerald-600">Enabled</div>
            </div>
          ))}
        </div>
      </section>
    </main>
  );
}
