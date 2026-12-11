"use client";

interface StatusBannerProps {
  variant: "error" | "warning" | "success" | "info";
  title?: string;
  message: string;
  actionLabel?: string;
  onAction?: () => void;
}

const VARIANT_STYLES: Record<StatusBannerProps["variant"], string> = {
  error: "border-rose-200 bg-rose-50 text-rose-900",
  warning: "border-amber-200 bg-amber-50 text-amber-900",
  success: "border-emerald-200 bg-emerald-50 text-emerald-900",
  info: "border-sky-200 bg-sky-50 text-sky-900",
};

const ACTION_STYLES: Record<StatusBannerProps["variant"], string> = {
  error: "bg-rose-600 text-white hover:bg-rose-700",
  warning: "bg-amber-600 text-white hover:bg-amber-700",
  success: "bg-emerald-600 text-white hover:bg-emerald-700",
  info: "bg-sky-600 text-white hover:bg-sky-700",
};

export function StatusBanner({
  variant,
  title,
  message,
  actionLabel,
  onAction,
}: StatusBannerProps) {
  return (
    <div
      role="alert"
      className={`flex flex-col gap-3 rounded-xl border p-4 sm:flex-row sm:items-center sm:justify-between ${VARIANT_STYLES[variant]}`}
    >
      <div className="space-y-0.5">
        {title ? <p className="text-sm font-semibold">{title}</p> : null}
        <p className="text-sm leading-relaxed">{message}</p>
      </div>
      {actionLabel && onAction ? (
        <button
          type="button"
          onClick={onAction}
          className={`shrink-0 rounded-lg px-3.5 py-2 text-xs font-semibold transition cursor-pointer ${ACTION_STYLES[variant]}`}
        >
          {actionLabel}
        </button>
      ) : null}
    </div>
  );
}
