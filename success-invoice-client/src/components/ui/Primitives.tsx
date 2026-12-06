import React from 'react';
import clsx from 'clsx';
import { Loader2, X } from 'lucide-react';

interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary' | 'outline' | 'ghost' | 'danger';
  size?: 'sm' | 'md' | 'lg';
  loading?: boolean;
}

export const Button: React.FC<ButtonProps> = ({
  variant = 'primary',
  size = 'md',
  loading = false,
  disabled,
  className,
  children,
  ...rest
}) => {
  const variants: Record<NonNullable<ButtonProps['variant']>, string> = {
    primary: 'bg-[#2563EB] text-white hover:bg-[#1D4ED8] focus:ring-[#93C5FD] shadow-sm',
    secondary: 'bg-[#DBEAFE] text-[#172554] hover:bg-[#BFDBFE] focus:ring-[#93C5FD]',
    outline: 'bg-white text-[#172554] border border-[#BFDBFE] hover:bg-[#EEF6FF] focus:ring-[#93C5FD]',
    ghost: 'bg-transparent text-[#1E40AF] hover:bg-[#DBEAFE]/70 focus:ring-[#93C5FD]',
    danger: 'bg-rose-600 text-white hover:bg-rose-700 focus:ring-rose-300 shadow-sm',
  };

  const sizes: Record<NonNullable<ButtonProps['size']>, string> = {
    sm: 'px-3 py-1.5 text-xs rounded-lg gap-1.5',
    md: 'px-4 py-2 text-sm rounded-xl gap-2',
    lg: 'px-5 py-2.5 text-base rounded-xl gap-2',
  };

  return (
    <button
      disabled={disabled || loading}
      className={clsx(
        'inline-flex items-center justify-center font-semibold transition-all focus:outline-none focus:ring-2 focus:ring-offset-1 disabled:opacity-50 disabled:cursor-not-allowed cursor-pointer',
        variants[variant],
        sizes[size],
        className,
      )}
      {...rest}
    >
      {loading && <Loader2 className="h-4 w-4 animate-spin" />}
      {children}
    </button>
  );
};

export const Card: React.FC<{ children: React.ReactNode; className?: string }> = ({ children, className }) => (
  <div className={clsx('bg-white rounded-2xl border border-[#DBEAFE] shadow-xs', className)}>{children}</div>
);

interface BadgeProps {
  children: React.ReactNode;
  variant?: 'blue' | 'navy' | 'green' | 'amber' | 'red' | 'slate';
  className?: string;
}

export const Badge: React.FC<BadgeProps> = ({ children, variant = 'blue', className }) => {
  const styles = {
    blue: 'bg-[#DBEAFE] text-[#1E40AF] border-[#BFDBFE]',
    navy: 'bg-[#172554] text-white border-[#172554]',
    green: 'bg-emerald-50 text-emerald-700 border-emerald-200',
    amber: 'bg-amber-50 text-amber-800 border-amber-200',
    red: 'bg-rose-50 text-rose-700 border-rose-200',
    slate: 'bg-slate-100 text-slate-700 border-slate-200',
  };

  return (
    <span
      className={clsx(
        'inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold border',
        styles[variant],
        className,
      )}
    >
      {children}
    </span>
  );
};

interface FieldProps extends React.InputHTMLAttributes<HTMLInputElement> {
  label?: string;
  error?: string;
  hint?: string;
}

export const Input: React.FC<FieldProps> = ({ label, error, hint, id, className, ...rest }) => {
  const inputId = id || label?.toLowerCase().replace(/\s+/g, '-');
  return (
    <div className="space-y-1">
      {label && (
        <label htmlFor={inputId} className="block text-xs font-semibold text-[#172554]">
          {label}
          {rest.required && <span className="text-rose-500 ml-0.5">*</span>}
        </label>
      )}
      <input
        id={inputId}
        className={clsx(
          'w-full rounded-xl border bg-white px-3.5 py-2 text-sm text-[#172554] placeholder:text-slate-400 transition-colors focus:outline-none focus:ring-2 focus:ring-[#93C5FD] focus:border-[#3B82F6]',
          error ? 'border-rose-400' : 'border-[#BFDBFE]',
          className,
        )}
        {...rest}
      />
      {error && <p className="text-xs text-rose-600">{error}</p>}
      {!error && hint && <p className="text-xs text-slate-500">{hint}</p>}
    </div>
  );
};

interface SelectProps extends React.SelectHTMLAttributes<HTMLSelectElement> {
  label?: string;
  error?: string;
}

export const Select: React.FC<SelectProps> = ({ label, error, id, className, children, ...rest }) => {
  const selectId = id || label?.toLowerCase().replace(/\s+/g, '-');
  return (
    <div className="space-y-1">
      {label && (
        <label htmlFor={selectId} className="block text-xs font-semibold text-[#172554]">
          {label}
          {rest.required && <span className="text-rose-500 ml-0.5">*</span>}
        </label>
      )}
      <select
        id={selectId}
        className={clsx(
          'w-full rounded-xl border bg-white px-3.5 py-2 text-sm text-[#172554] transition-colors focus:outline-none focus:ring-2 focus:ring-[#93C5FD] focus:border-[#3B82F6]',
          error ? 'border-rose-400' : 'border-[#BFDBFE]',
          className,
        )}
        {...rest}
      >
        {children}
      </select>
      {error && <p className="text-xs text-rose-600">{error}</p>}
    </div>
  );
};

interface TextareaProps extends React.TextareaHTMLAttributes<HTMLTextAreaElement> {
  label?: string;
  error?: string;
}

export const Textarea: React.FC<TextareaProps> = ({ label, error, id, className, ...rest }) => {
  const taId = id || label?.toLowerCase().replace(/\s+/g, '-');
  return (
    <div className="space-y-1">
      {label && (
        <label htmlFor={taId} className="block text-xs font-semibold text-[#172554]">
          {label}
          {rest.required && <span className="text-rose-500 ml-0.5">*</span>}
        </label>
      )}
      <textarea
        id={taId}
        className={clsx(
          'w-full rounded-xl border bg-white px-3.5 py-2 text-sm text-[#172554] placeholder:text-slate-400 transition-colors focus:outline-none focus:ring-2 focus:ring-[#93C5FD] focus:border-[#3B82F6]',
          error ? 'border-rose-400' : 'border-[#BFDBFE]',
          className,
        )}
        {...rest}
      />
      {error && <p className="text-xs text-rose-600">{error}</p>}
    </div>
  );
};

interface ModalProps {
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: string;
  size?: 'md' | 'lg' | 'xl';
  children: React.ReactNode;
}

export const Modal: React.FC<ModalProps> = ({ open, onClose, title, subtitle, size = 'md', children }) => {
  if (!open) return null;
  const maxWidth = size === 'xl' ? 'max-w-4xl' : size === 'lg' ? 'max-w-2xl' : 'max-w-lg';

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#172554]/45 backdrop-blur-[2px] p-4 overflow-y-auto"
      role="dialog"
      aria-modal="true"
      aria-label={title}
    >
      <div className={clsx('w-full bg-white rounded-2xl border border-[#BFDBFE] shadow-2xl my-auto', maxWidth)}>
        <div className="flex items-start justify-between px-6 py-4 border-b border-[#DBEAFE] bg-[#EEF6FF]/60 rounded-t-2xl">
          <div>
            <h2 className="text-lg font-bold text-[#172554]">{title}</h2>
            {subtitle && <p className="text-xs text-slate-600 mt-0.5">{subtitle}</p>}
          </div>
          <button
            type="button"
            onClick={onClose}
            className="p-1.5 rounded-lg text-slate-500 hover:bg-[#DBEAFE] hover:text-[#172554] cursor-pointer"
            aria-label="Close modal"
          >
            <X className="h-5 w-5" />
          </button>
        </div>
        <div className="p-6 max-h-[80vh] overflow-y-auto">{children}</div>
      </div>
    </div>
  );
};

export const EmptyState: React.FC<{
  icon: React.ReactNode;
  title: string;
  description: string;
  action?: React.ReactNode;
}> = ({ icon, title, description, action }) => (
  <div className="flex flex-col items-center justify-center py-14 px-6 text-center">
    <div className="h-14 w-14 rounded-2xl bg-[#DBEAFE] text-[#2563EB] flex items-center justify-center mb-4">
      {icon}
    </div>
    <h3 className="text-base font-bold text-[#172554]">{title}</h3>
    <p className="text-sm text-slate-500 mt-1 max-w-md">{description}</p>
    {action && <div className="mt-5">{action}</div>}
  </div>
);

