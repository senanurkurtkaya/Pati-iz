import type { Metadata } from "next";
import { AccountSettings } from "@/features/account/AccountSettings";

export const metadata: Metadata = { title: "Hesabım" };

export default function AccountPage() {
  return <AccountSettings />;
}
