# Zastaví a odstráni kontajnery EarthView (nastavenia vo zväzku earthview-home ostanú).
docker rm -f earthview earthview-wslg 2>$null | Out-Null
Write-Host 'EarthView v Dockeri je zastavený.' -ForegroundColor Green
