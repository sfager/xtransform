<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:variable name="inc-var" select="'from-include'"/>
<xsl:template name="from-inc"><xsl:value-of select="count(//book)"/></xsl:template>
</xsl:stylesheet>
